using Godot;

namespace Refii.Lighting;

public partial class Engine_PostFxEffect
{

    /// <summary>
    /// What the second half of the chain needs from the first. The first half (highlight, additive layer, light shafts)
    /// belongs to the scene and always runs at the size the scene was drawn at. The second (bloom, sun rays, depth of
    /// field, tone mapping) works on a picture, and can also run on the one an upscaler made.
    /// </summary>
    private struct PictureInputs
    {
        public uint View;
        public Rid Depth;
        public Basis CamBasis;
        public Vector3 CamOrigin;
        public Projection Projection;
        public Projection InvProjection;
        public Engine_PostFxSunSources.Sources Sun;
        public bool SunOnScreen;
        public Vector2 SunUv;
        public bool Meter;
        public bool BloomOn;
        public bool RaysOn;
        public bool DofOn;
        public bool DofReady;
        public bool RunHalo;
        public Rid HaloSprites;
        public int HaloCount;
        public float HaloPx;
        public float HaloPy;
        public float FrameTime;
    }

    /// <summary>This frame's second half, until the upscaler has run.</summary>
    private PictureInputs? _waiting;

    private Engine_PostFxAfterUpscale? _afterUpscale;

    /// <summary>
    /// The effect that runs this chain's second half after the upscaler, to be placed in the same compositor. Null on an
    /// engine that has no such place.
    /// </summary>
    public Engine_PostFxAfterUpscale? AfterUpscale =>
        _afterUpscale ??= Engine_PostFxAfterUpscale.Supported ? new Engine_PostFxAfterUpscale { Chain = this } : null;

    /// <summary>
    /// Whether this frame's second half waits for the upscaler. The classic looks keep their place: they are the title's
    /// chain, pixel for pixel at the size it is drawn at.
    /// </summary>
    private bool WaitsForUpscaler(RenderSceneBuffersRD buffers, uint views) =>
        _afterUpscale is not null && Engine_PostFxAfterUpscale.Wanted && views == 1 && !ClassicPost &&
        !Refii.Models.Engine_ClassicMaterial.Active && !Refii.Core.Engine_RendererMode.ClassicActive &&
        _colourRoute == Engine_PostFxModel.ColourRoute.Direct &&
        Engine_PostFxAfterUpscale.IsTemporalUpscaler((int)buffers.GetScaling3DMode());

    /// <summary>Render thread, after the upscaler: the second half of the frame that is waiting, if one is.</summary>
    internal void RunAfterUpscale(RenderData renderData)
    {
        if (_waiting is not { } picture)
        {
            return;
        }

        _waiting = null;
        if (Refii.Core.Engine_RdHealth.IsDeviceLost || !_ready || _rd is null)
        {
            return;
        }

        using RenderSceneBuffers? sceneBuffers = renderData.GetRenderSceneBuffers();
        if (sceneBuffers is not RenderSceneBuffersRD buffers)
        {
            return;
        }

        // An upscaler that could not run this frame leaves the scene's own picture on the screen.
        bool upscaled = buffers.HasTexture(Engine_PostFxAfterUpscale.BuffersContext, Engine_PostFxAfterUpscale.UpscaledTexture);
        Rid colour = upscaled
            ? buffers.GetTexture(Engine_PostFxAfterUpscale.BuffersContext, Engine_PostFxAfterUpscale.UpscaledTexture)
            : buffers.GetColorLayer(0, false);
        Vector2I size = upscaled ? buffers.GetTargetSize() : buffers.GetInternalSize();
        if (!colour.IsValid || !picture.Depth.IsValid || !_rd.TextureIsValid(picture.Depth))
        {
            return;
        }

        FinishPicture(colour, size, buffers, in picture);
        FinishFrame(picture.Meter, size, picture.FrameTime);
    }

    /// <summary>The chain from the bloom's downscale to the tone mapped picture, in place.</summary>
    /// <param name="colour">The picture: the scene's own, or an upscaled one.</param>
    /// <param name="size">Its size. The depth may be smaller.</param>
    /// <param name="buffers">This frame's buffers.</param>
    /// <param name="p">What the first half found.</param>
    private void FinishPicture(Rid colour, Vector2I size, RenderSceneBuffersRD buffers, in PictureInputs p)
    {
        if (p.Meter || p.BloomOn || p.DofOn || p.RaysOn)
        {
            BeginBatch();
            Downscale4(colour, size);
        }

        // THE RAYS ARE A RADIAL BLUR OF THE SUN LAYER — not of the scene, and not of a
        // synthesized beams billboard. Decoded from the frame segment (sub_821CB750): the
        // guest draws the depth-tested sun/moon discs into their own half-res [0,1] UNORM
        // layer (off_8331A9A8), DOWNSCALE2Xes it and runs RADIALBLUR on it TWICE, and that
        // buffer feeds the bright pass. SunLayer is the layer's content with the guest's
        // own per-pixel Z test, so a hill in front of the sun kills the rays exactly as
        // far as it covers.
        // Under classic the layer holds what the title draws there, the SUN BEAMS (PS 0121,
        // `sub_821CB750` 0x821CB958), and the glow layer takes the moon bloom and the sun disc
        // (Engine_ClassicSkyLayers).
        bool classicSky = Refii.Models.Engine_ClassicMaterial.Active && Engine_ClassicSkyLayers.Snapshot(_skyFrame);
        if (Refii.Models.Engine_ClassicMaterial.Active)
        {
            EndBatch();
            ClearRaysIfDirty();
            if (classicSky && p.RaysOn && ClassicBeams(p.Depth, p.CamBasis, p.CamOrigin, p.Projection, out Vector2 beamsUv))
            {
                _raysZeroCleared = false;
                Radial(0, beamsUv);
                Radial(1, beamsUv);
            }
        }
        else if (p.RaysOn && p.SunOnScreen && p.Sun.Disc.Active && p.Sun.Disc.TextureRid.IsValid &&
            RenderingServer.TextureGetRdTexture(p.Sun.Disc.TextureRid) is var discRd && discRd.IsValid)
        {
            _raysZeroCleared = false;
            BeginBatch();
            SunLayer(p.Depth, p.SunUv, p.Sun.Disc, discRd, p.CamBasis, p.CamOrigin, p.Projection);
            Radial(0, p.SunUv);
            Radial(1, p.SunUv);
        }
        else
        {
            ClearRaysIfDirty();
        }

        // The GLOW LAYER: every stated halo, rasterised with the scene depth in hand. Its
        // only consumer is the brightcut (the guest's off_8331A9CC feeds nothing else), so
        // with bloom off it need not exist at all.
        if (p.RunHalo)
        {
            BeginBatch();
            DispatchHaloLayer(p.Depth, p.CamBasis, p.CamOrigin, in p.InvProjection, p.HaloSprites, p.HaloCount, p.HaloPx, p.HaloPy);
        }
        else
        {
            ClearOcclIfDirty();
        }
        if (Refii.Models.Engine_ClassicMaterial.Active)
        {
            EndBatch();
            ClassicDecals(p.Depth, p.CamBasis, p.CamOrigin, p.Projection);
            _occlZeroCleared = false;
        }
        if (classicSky)
        {
            // Drawn even with bloom off: the sun disc's and moon bloom's pixels are the
            // glares' occlusion queries.
            EndBatch();
            ClassicGlow(p.Depth, p.CamBasis, p.CamOrigin, p.Projection);
            _occlZeroCleared = false;
        }

        if (p.BloomOn)
        {
            _bloomZeroCleared = false;
            BeginBatch();
            Brightcut();
            Gauss(_gaussBloomHSet, _bloom[0], _bloom[1], new Vector2I(1, 0), _bloomWeightsH);
            Gauss(_gaussBloomVSet, _bloom[1], _bloom[0], new Vector2I(0, 1), _bloomWeightsV);
        }
        else
        {
            ClearBloomIfDirty();
        }

        if (p.DofReady)
        {
            BeginBatch();
            if (!ClassicPost)
            {
                DofDownscale(colour, p.Depth, size, p.InvProjection);
            }
            Gauss(_gaussDofHSet, _quarter, _dof[0], new Vector2I(1, 0), _dofWeightsH);
            Gauss(_gaussDofVSet, _dof[0], _dof[1], new Vector2I(0, 1), _dofWeightsV);
        }

        if (_maskWanted)
        {
            EndBatch();
            Rid stencilDepth = buffers.GetMsaa3D() != RenderingServer.ViewportMsaa.Disabled
                ? buffers.GetDepthLayer(p.View, true)
                : p.Depth;
            if (!_satMask!.Build(stencilDepth))
            {
                Clear(_satMask.Texture);
            }
        }

        BeginBatch();
        Composite(colour, p.Depth, size, p.InvProjection);
        if (p.Meter)
        {
            Histogram();
        }
        if (_trapRatio > 0f && p.View == 0)
        {
            TrapCapture(colour, size);
        }
    }

    /// <summary>What happens once a frame, after its last view.</summary>
    private void FinishFrame(bool meterThisFrame, Vector2I size, float dt)
    {
        _firstFrame = false;
        _historyResetSeen = _historyResetGeneration;
        if (meterThisFrame)
        {
            _histogramValid = true;
        }

        if (_trapRatio > 0f)
        {
            TrapPoll();
        }

        if (_dumpPeriod > 0 && _frameIndex % _dumpPeriod == 0)
        {
            Dump(size, dt);
        }
    }
}
