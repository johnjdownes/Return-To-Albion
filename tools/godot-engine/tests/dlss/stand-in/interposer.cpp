// A stand-in for NVIDIA's sl.interposer.dll, for a machine without an RTX card. It holds no NVIDIA code.
// It writes what the engine passes to mock_sl.log, starts a line with BAD where that breaks a Streamline rule,
// and compares the motion vectors with the camera matrices. MOCK_* environment variables make it fail on purpose.
// Build: x86_64-w64-mingw32-g++-posix -std=gnu++17 -shared -static -fpermissive -isystem <SDK>/include interposer.cpp
// interposer.def -o sl.interposer.dll
#define SL_INTERPOSER
#include <windows.h>
#include <d3d12.h>
#include <dxgi1_6.h>
#include <sl.h>
#include <sl_consts.h>
#include <sl_dlss.h>
#include <sl_dlss_d.h>
#include <sl_dlss_g.h>
#include <sl_pcl.h>
#include <sl_reflex.h>
#include <stdio.h>
#include <math.h>
#include <map>
#include <mutex>
#include <string>
using namespace sl;
#define EX extern "C" __declspec(dllexport)
static FILE *f;
static std::mutex mx;
static ID3D12Device *dev;
static bool fgLoaded = true;
static uint32_t frameNo;
static void L(const char *fmt, ...) {
	std::lock_guard<std::mutex> g(mx);
	if (!f) f = fopen("mock_sl.log", "w");
	va_list a;
	va_start(a, fmt);
	vfprintf(f, fmt, a);
	va_end(a);
	fputc('\n', f);
	fflush(f);
}
static int env(const char *n, int d) {
	char b[64];
	return GetEnvironmentVariableA(n, b, 64) ? atoi(b) : d;
}
struct Tok : FrameToken {
	uint32_t n;
	operator uint32_t() const override {
		return n;
	}
};
static Tok toks[8];
static uint32_t tn;
struct Tag {
	ID3D12Resource *r;
	uint32_t state, w, h;
	ResourceLifecycle life;
	uint32_t frame;
};
static std::map<uint32_t, std::map<uint32_t, Tag>> tags;
static std::map<uint32_t, Constants> consts;
static std::map<uint32_t, uint32_t> constFrame;
static DLSSGMode mode = DLSSGMode::eOff;
static uint32_t gen;
static ReflexMode reflex = ReflexMode::eOff;
static uint32_t fgView;
static void check();
static uint32_t lastMark[32];
static ID3D12Resource *rb[2];
static D3D12_PLACED_SUBRESOURCE_FOOTPRINT fp[2];
static Constants rc;
static int rbWait = -1;
static bool rbDone;
static ID3D12Resource *hudless;
static D3D12_PLACED_SUBRESOURCE_FOOTPRINT hudlessFp;
static int hudlessWait = -1;
static void dumpHudless();
static void dumpGuides();

EX Result slInit(const Preferences &p, uint64_t v) {
	L("init version %llx flags %llx features %u project %s engine %s plugins %ls", (unsigned long long)v,
	  (unsigned long long)p.flags, p.numFeaturesToLoad, p.projectId, p.engineVersion, p.pathsToPlugins[0]);
	return env("MOCK_INIT", 0) ? Result(env("MOCK_INIT", 0)) : Result::eOk;
}
EX Result slShutdown() {
	L("shutdown");
	return Result::eOk;
}
EX Result slIsFeatureSupported(Feature ft, const AdapterInfo &a) {
	int e = env("MOCK_UNSUP", 0);
	int fge = env("MOCK_FG", 0);
	int rre = env("MOCK_RR", 0);
	L("supported? %u luid %u bytes", ft, a.deviceLUIDSizeInBytes);
	if (e) return Result(e);
	if (ft == kFeatureDLSS_G && fge) return Result(fge);
	if (ft == kFeatureDLSS_RR && rre) return Result(rre);
	return Result::eOk;
}
EX Result slSetFeatureLoaded(Feature ft, bool l) {
	L("frame %u load feature %u = %d", frameNo, ft, l);
	if (env("MOCK_NOLOAD", 0) && l) return Result::eErrorFeatureFailedToLoad;
	fgLoaded = l;
	return Result::eOk;
}
EX Result slGetNewFrameToken(FrameToken *&t, const uint32_t *) {
	if (rbWait >= 0 && rbWait-- == 0) check();
	if (hudlessWait >= 0 && hudlessWait-- == 0) dumpHudless();
	dumpGuides();
	tn++;
	Tok &k = toks[tn % 8];
	k.n = tn;
	t = &k;
	return Result::eOk;
}
EX Result slSetD3DDevice(void *d) {
	dev = (ID3D12Device *)d;
	L("device set");
	return Result::eOk;
}
EX Result slSetConstants(const Constants &c, const FrameToken &t, const ViewportHandle &v) {
	uint32_t id = v;
	if (constFrame[id] == (uint32_t)t) {
		L("DUPLICATE constants frame %u view %u", (uint32_t)t, id);
		return Result::eErrorDuplicatedConstants;
	}
	constFrame[id] = t;
	consts[id] = c;
	if (c.reset == eTrue) L("frame %u view %u reset", (uint32_t)t, id);
	return Result::eOk;
}
// Copies a texture to where the CPU can read it a few frames later.
static ID3D12Resource *copyOut(ID3D12GraphicsCommandList *cl, const Tag &t, D3D12_PLACED_SUBRESOURCE_FOOTPRINT *f) {
	ID3D12Resource *made;
	D3D12_RESOURCE_DESC d;
	t.r->GetDesc(&d);
	UINT64 total;
	dev->GetCopyableFootprints(&d, 0, 1, 0, f, nullptr, nullptr, &total);
	D3D12_HEAP_PROPERTIES hp = {};
	hp.Type = D3D12_HEAP_TYPE_READBACK;
	D3D12_RESOURCE_DESC b = {};
	b.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
	b.Width = total;
	b.Height = b.DepthOrArraySize = b.MipLevels = 1;
	b.SampleDesc.Count = 1;
	b.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
	dev->CreateCommittedResource(&hp, D3D12_HEAP_FLAG_NONE, &b, D3D12_RESOURCE_STATE_COPY_DEST, nullptr, IID_PPV_ARGS(&made));
	D3D12_RESOURCE_BARRIER br = {};
	br.Transition.pResource = t.r;
	br.Transition.StateBefore = (D3D12_RESOURCE_STATES)t.state;
	br.Transition.StateAfter = D3D12_RESOURCE_STATE_COPY_SOURCE;
	cl->ResourceBarrier(1, &br);
	D3D12_TEXTURE_COPY_LOCATION s = {}, o = {};
	s.pResource = t.r;
	s.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
	o.pResource = made;
	o.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
	o.PlacedFootprint = *f;
	cl->CopyTextureRegion(&o, 0, 0, 0, &s, nullptr);
	std::swap(br.Transition.StateBefore, br.Transition.StateAfter);
	cl->ResourceBarrier(1, &br);
	return made;
}
EX Result slSetTagForFrame(const FrameToken &t, const ViewportHandle &v, const ResourceTag *g, uint32_t n,
						   CommandBuffer *cb) {
	if (!cb) L("BAD no command list");
	for (uint32_t i = 0; i < n; i++) {
		D3D12_RESOURCE_DESC d;
		ID3D12Resource *r = (ID3D12Resource *)g[i].resource->native;
		r->GetDesc(&d);
		if (d.Width < g[i].extent.width || d.Height < g[i].extent.height || !g[i].extent.width)
			L("BAD extent tag %u: %llux%u vs %ux%u", g[i].type, d.Width, d.Height, g[i].extent.width,
			  g[i].extent.height);
		Tag &old = tags[v][g[i].type];
		if (old.w != g[i].extent.width || old.r != r)
			L("frame %u view %u tag %u %ux%u format %u/%u state %x life %d", (uint32_t)t, (uint32_t)v, g[i].type,
			  g[i].extent.width, g[i].extent.height, d.Format, g[i].resource->nativeFormat, g[i].resource->state,
			  g[i].lifecycle);
		old = {r, g[i].resource->state, g[i].extent.width, g[i].extent.height, g[i].lifecycle, t};
		if (g[i].type == kBufferTypeHUDLessColor && (uint32_t)t == (uint32_t)env("MOCK_DUMP", 0)) {
			hudless = copyOut((ID3D12GraphicsCommandList *)cb, old, &hudlessFp);
			hudlessWait = 6;
		}
	}
	return Result::eOk;
}
// MOCK_DUMP=<frame>: that frame's picture without the HUD, to compare with what is on the screen.
static void dumpHudless() {
	if (!hudless) return;
	char *p = nullptr;
	if (SUCCEEDED(hudless->Map(0, nullptr, (void **)&p))) {
		auto &g = hudlessFp.Footprint;
		FILE *o = fopen("mock_hudless.raw", "wb");
		if (o) {
			for (UINT y = 0; y < g.Height; y++) fwrite(p + y * g.RowPitch, 4, g.Width, o);
			fclose(o);
			L("hudless %ux%u format %u written", g.Width, g.Height, g.Format);
		}
		hudless->Unmap(0, nullptr);
	}
	hudless->Release();
	hudless = nullptr;
}
static void readback(ID3D12GraphicsCommandList *cl, uint32_t view) {
	for (int i = 0; i < 2; i++) rb[i] = copyOut(cl, tags[view][i], &fp[i]);
	rc = consts[view];
	rbWait = 6;
}
static float half(uint16_t h) {
	int e = (h >> 10) & 31, m = h & 1023;
	float v = e == 0 ? ldexpf(m, -24) : ldexpf(1024 + m, e - 25);
	return h & 0x8000 ? -v : v;
}
static void check() {
	char *p[2];
	rb[0]->Map(0, nullptr, (void **)&p[0]);
	rb[1]->Map(0, nullptr, (void **)&p[1]);
	int W = fp[0].Footprint.Width, H = fp[0].Footprint.Height;
	double worst = 0, sum = 0, mag = 0;
	int n = 0, moving = 0;
	for (int y = 4; y < H; y += 7)
		for (int x = 4; x < W; x += 7) {
			float z = *(float *)(p[0] + y * fp[0].Footprint.RowPitch + x * 4);
			uint16_t *m = (uint16_t *)(p[1] + y * fp[1].Footprint.RowPitch + x * 4);
			float mx_ = half(m[0]), my = half(m[1]);
			float u = (x + .5f) / W, v = (y + .5f) / H, in[4] = {u * 2 - 1, 1 - v * 2, z, 1}, o[4] = {};
			for (int c = 0; c < 4; c++)
				for (int r = 0; r < 4; r++) o[c] += in[r] * (&rc.clipToPrevClip[r].x)[c];
			float pu = (o[0] / o[3] + 1) / 2, pv = (1 - o[1] / o[3]) / 2;
			double e = hypot((u + mx_ - pu) * W, (v + my - pv) * H);
			sum += e;
			if (e > 0.5) moving++;
			if (e > worst) worst = e;
			mag += hypot(mx_ * W, my * H);
			n++;
		}
	L("READBACK %dx%d: mean motion %.3f px, mean error %.4f px, worst %.3f, over half a pixel %.2f%%", W, H, mag / n,
	  sum / n, worst, 100.0 * moving / n);
	L("camera near %g far %g fov %g aspect %g pos %g %g %g fwd %g %g %g up %g %g %g right %g %g %g jitter %g %g",
	  rc.cameraNear, rc.cameraFar, rc.cameraFOV, rc.cameraAspectRatio, rc.cameraPos.x, rc.cameraPos.y, rc.cameraPos.z,
	  rc.cameraFwd.x, rc.cameraFwd.y, rc.cameraFwd.z, rc.cameraUp.x, rc.cameraUp.y, rc.cameraUp.z, rc.cameraRight.x,
	  rc.cameraRight.y, rc.cameraRight.z, rc.jitterOffset.x, rc.jitterOffset.y);
	float *a = &rc.cameraViewToClip[0].x;
	L("proj %g %g %g %g | %g %g %g %g | %g %g %g %g | %g %g %g %g", a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7],
	  a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]);
	rbDone = true;
}
// MOCK_GUIDES=<frame>: what Ray Reconstruction is given in that frame, as mock_guide_<buffer type>.raw.
struct Guide {
	uint32_t type;
	ID3D12Resource *r;
	D3D12_PLACED_SUBRESOURCE_FOOTPRINT f;
};
static std::map<uint32_t, Guide> guides;
static int guidesWait = -1;
static void dumpGuides() {
	if (guidesWait < 0 || guidesWait-- > 0) return;
	for (auto &[type, g] : guides) {
		char *p = nullptr, name[64];
		if (FAILED(g.r->Map(0, nullptr, (void **)&p))) continue;
		snprintf(name, 64, "mock_guide_%u.raw", type);
		if (FILE *o = fopen(name, "wb")) {
			fwrite(p, g.f.Footprint.RowPitch, g.f.Footprint.Height, o);
			fclose(o);
		}
		L("GUIDE %u %u %u pitch %u format %u", type, g.f.Footprint.Width, g.f.Footprint.Height, g.f.Footprint.RowPitch,
		  g.f.Footprint.Format);
		g.r->Unmap(0, nullptr);
	}
}
static std::map<uint32_t, DLSSDOptions> rrOptions;
static void checkReconstruction(uint32_t v, uint32_t t, ID3D12GraphicsCommandList *cl) {
	static const uint32_t needed[] = {kBufferTypeScalingInputColor, kBufferTypeDepth, kBufferTypeMotionVectors,
									  kBufferTypeAlbedo, kBufferTypeSpecularAlbedo, kBufferTypeNormalRoughness,
									  kBufferTypeColorBeforeTransparency};
	Tag &c = tags[v][kBufferTypeScalingInputColor];
	for (uint32_t type : needed) {
		Tag &g = tags[v][type];
		if (g.frame != t || !g.r) {
			L("BAD reconstruct frame %u without buffer %u", t, type);
			return;
		}
		if (g.w != c.w || g.h != c.h) L("BAD reconstruct buffer %u is %ux%u, color %ux%u", type, g.w, g.h, c.w, c.h);
	}
	D3D12_RESOURCE_DESC a, b;
	c.r->GetDesc(&a);
	tags[v][kBufferTypeColorBeforeTransparency].r->GetDesc(&b);
	if (a.Format != b.Format) L("BAD color before transparency has format %u, color %u", b.Format, a.Format);
	const DLSSDOptions &o = rrOptions[v];
	const Constants &k = consts[v];
	const float4x4 &w = o.cameraViewToWorld, &i = o.worldToCameraView;
	if (o.normalRoughnessMode != DLSSDNormalRoughnessMode::ePacked || o.colorBuffersHDR != eTrue)
		L("BAD reconstruct options");
	double off = 0;
	for (int r = 0; r < 4; r++)
		for (int q = 0; q < 4; q++) {
			double sum = 0;
			for (int m = 0; m < 4; m++) sum += (&w[r].x)[m] * (&i[m].x)[q];
			off = fmax(off, fabs(sum - (r == q)));
		}
	const float want[4][3] = {{k.cameraRight.x, k.cameraRight.y, k.cameraRight.z},
							  {k.cameraUp.x, k.cameraUp.y, k.cameraUp.z},
							  {k.cameraFwd.x, k.cameraFwd.y, k.cameraFwd.z},
							  {k.cameraPos.x, k.cameraPos.y, k.cameraPos.z}};
	for (int r = 0; r < 4; r++)
		for (int q = 0; q < 3; q++) off = fmax(off, fabs((&w[r].x)[q] - want[r][q]));
	if (off > 1e-3) L("BAD reconstruct camera matrices, off by %g", off);
	const bool distance = tags[v][kBufferTypeSpecularHitDistance].frame == t;
	static int last = -1;
	if (last != (int)distance) L("frame %u view %u reconstruct, hit distance %d", t, v, distance);
	last = distance;
	if (t == (uint32_t)env("MOCK_GUIDES", 0)) {
		for (auto &[type, g] : tags[v])
			if (g.frame == t && g.r && type != kBufferTypeScalingOutputColor) {
				guides[type].r = copyOut(cl, g, &guides[type].f);
				guidesWait = 6;
			}
	}
}
EX Result slEvaluateFeature(Feature ft, const FrameToken &t, const BaseStructure **in, uint32_t n, CommandBuffer *cb) {
	uint32_t v = *(const ViewportHandle *)in[0];
	auto *cl = (ID3D12GraphicsCommandList *)cb;
	Tag &c = tags[v][kBufferTypeScalingInputColor], &o = tags[v][kBufferTypeScalingOutputColor];
	if (constFrame[v] != (uint32_t)t || c.frame != (uint32_t)t || o.frame != (uint32_t)t || o.state != 8)
		L("BAD evaluate frame %u view %u", (uint32_t)t, v);
	if (env("MOCK_EVALFAIL", 0) && (uint32_t)t > 20) return Result::eErrorNGXFailed;
	if (ft == kFeatureDLSS_RR) {
		if (env("MOCK_RRFAIL", 0) && (uint32_t)t > 40) return Result::eErrorNGXFailed;
		checkReconstruction(v, t, cl);
	}
	static Feature lastFeature;
	if (lastFeature != ft) L("frame %u view %u evaluates feature %u", (uint32_t)t, v, ft);
	lastFeature = ft;
	D3D12_RESOURCE_BARRIER b[2] = {};
	b[0].Transition.pResource = c.r;
	b[0].Transition.StateBefore = (D3D12_RESOURCE_STATES)c.state;
	b[0].Transition.StateAfter = D3D12_RESOURCE_STATE_COPY_SOURCE;
	b[1].Transition.pResource = o.r;
	b[1].Transition.StateBefore = (D3D12_RESOURCE_STATES)o.state;
	b[1].Transition.StateAfter = D3D12_RESOURCE_STATE_COPY_DEST;
	cl->ResourceBarrier(2, b);
	D3D12_TEXTURE_COPY_LOCATION s = {}, d = {};
	s.pResource = c.r;
	s.Type = d.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
	d.pResource = o.r;
	D3D12_BOX bx = {0, 0, 0, c.w, c.h, 1};
	cl->CopyTextureRegion(&d, 0, 0, 0, &s, &bx);
	for (int i = 0; i < 2; i++) std::swap(b[i].Transition.StateBefore, b[i].Transition.StateAfter);
	cl->ResourceBarrier(2, b);
	if (!rbDone && rbWait < 0 && (uint32_t)t > 40) readback(cl, v);
	static ID3D12DescriptorHeap *junk;
	if (!junk) {
		D3D12_DESCRIPTOR_HEAP_DESC h = {};
		h.Type = D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV;
		h.NumDescriptors = 1;
		h.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE;
		dev->CreateDescriptorHeap(&h, IID_PPV_ARGS(&junk));
	}
	cl->SetDescriptorHeaps(1, &junk);
	cl->SetComputeRootSignature(nullptr);
	cl->SetGraphicsRootSignature(nullptr);	// As the real one leaves it.
	return Result::eOk;
}
EX Result slFreeResources(Feature ft, const ViewportHandle &v) {
	L("frame %u free feature %u view %u", frameNo, ft, (uint32_t)v);
	return Result::eOk;
}
EX Result slGetNativeInterface(void *p, void **b) {
	*b = p;
	((IUnknown *)p)->AddRef();
	return Result::eOk;
}
static Result optimal(const DLSSOptions &o, DLSSOptimalSettings &s) {
	float r = o.mode == DLSSMode::eDLAA				? 1
			  : o.mode == DLSSMode::eMaxQuality		? 1 / 1.5f
			  : o.mode == DLSSMode::eBalanced		? .58f
			  : o.mode == DLSSMode::eMaxPerformance ? .5f
													: 1 / 3.f;
	if (o.outputWidth < 64) return Result::eErrorInvalidParameter;
	s.optimalRenderWidth = roundf(o.outputWidth * r);
	s.optimalRenderHeight = roundf(o.outputHeight * r);
	s.renderWidthMin = s.renderWidthMax = s.optimalRenderWidth;
	s.renderHeightMin = s.renderHeightMax = s.optimalRenderHeight;
	if (r > .4 && r < 1) {
		s.renderWidthMin = o.outputWidth / 2;
		s.renderHeightMin = o.outputHeight / 2;
		s.renderWidthMax = o.outputWidth;
		s.renderHeightMax = o.outputHeight;
	}
	return Result::eOk;
}
static Result dlssSet(const ViewportHandle &v, const DLSSOptions &o) {
	static int last = -1;
	if (last != (int)o.mode)
		L("view %u dlss mode %d %ux%u preset %d", (uint32_t)v, (int)o.mode, o.outputWidth, o.outputHeight,
		  (int)o.qualityPreset);
	last = (int)o.mode;
	return Result::eOk;
}
// Like the real one, it takes only one size for each mode.
static Result rrOptimal(const DLSSDOptions &o, DLSSDOptimalSettings &s) {
	DLSSOptions d;
	DLSSOptimalSettings e;
	d.mode = o.mode;
	d.outputWidth = o.outputWidth;
	d.outputHeight = o.outputHeight;
	Result result = optimal(d, e);
	s.optimalRenderWidth = s.renderWidthMin = s.renderWidthMax = e.optimalRenderWidth;
	s.optimalRenderHeight = s.renderHeightMin = s.renderHeightMax = e.optimalRenderHeight;
	return result;
}
static Result rrSet(const ViewportHandle &v, const DLSSDOptions &o) {
	if (rrOptions[v].mode != o.mode)
		L("view %u reconstruct mode %d %ux%u", (uint32_t)v, (int)o.mode, o.outputWidth, o.outputHeight);
	rrOptions[v] = o;
	DLSSDOptimalSettings s;
	Tag &c = tags[v][kBufferTypeScalingInputColor];
	if (rrOptimal(o, s) == Result::eOk && (c.w != s.optimalRenderWidth || c.h != s.optimalRenderHeight))
		L("BAD reconstruct from %ux%u, takes %ux%u", c.w, c.h, s.optimalRenderWidth, s.optimalRenderHeight);
	return Result::eOk;
}
static Result fgState(const ViewportHandle &v, DLSSGState &s, const DLSSGOptions *) {
	frameNo++;
	s.numFramesToGenerateMax = env("MOCK_MAX", 3);
	s.bIsVsyncSupportAvailable = env("MOCK_VSYNC", 0) ? eTrue : eFalse;
	s.numFramesActuallyPresented = mode == DLSSGMode::eOn ? gen + 1 : 1;
	s.status = DLSSGStatus::eOk;
	s.minWidthOrHeight = 128;
	if (mode == DLSSGMode::eOn && env("MOCK_FGFAIL", 0)) s.status = DLSSGStatus::eFailResolutionTooLow;
	return Result::eOk;
}
static Result fgSet(const ViewportHandle &v, const DLSSGOptions &o) {
	L("present %u view %u FG mode %d frames %u output %ux%u render %ux%u flags %x", lastMark[4], (uint32_t)v,
	  (int)o.mode, o.numFramesToGenerate, o.colorWidth, o.colorHeight, o.mvecDepthWidth, o.mvecDepthHeight,
	  (uint32_t)o.flags);
	if (o.mode == DLSSGMode::eOn && (!fgLoaded || reflex == ReflexMode::eOff))
		L("BAD frame generation without its needs");
	mode = o.mode;
	gen = o.numFramesToGenerate;
	fgView = v;
	return Result::eOk;
}
static Result rxSet(const ReflexOptions &o) {
	L("reflex mode %d", (int)o.mode);
	reflex = o.mode;
	return Result::eOk;
}
static uint32_t slept;
static Result rxSleep(const FrameToken &t) {
	slept = t;
	return Result::eOk;
}
static Result pclMark(PCLMarker m, const FrameToken &t) {
	uint32_t n = t, i = (uint32_t)m;
	static uint32_t seen;
	if (lastMark[i] == n) L("BAD marker %u twice for frame %u", i, n);
	if (i && i < 6 && lastMark[i - 1] != n) {
		static int c;
		if (c++ < 20) L("ORDER marker %u frame %u but previous marker was frame %u", i, n, lastMark[i - 1]);
	}
	lastMark[i] = n;
	if (i == 4 && mode == DLSSGMode::eOn) {
		auto &g = tags[fgView];
		if (g[0].frame != n || g[1].frame != n || constFrame[fgView] != n) L("BAD present frame %u without data", n);
		if (g[2].frame != n) L("frame %u no hudless", n);
	}
	seen++;
	return Result::eOk;
}
EX Result slGetFeatureFunction(Feature, const char *n, void *&fn) {
	std::string s = n;
	fn = s == "slDLSSGetOptimalSettings" ? (void *)optimal
		 : s == "slDLSSSetOptions"		 ? (void *)dlssSet
		 : s == "slDLSSDGetOptimalSettings" ? (void *)rrOptimal
		 : s == "slDLSSDSetOptions"		 ? (void *)rrSet
		 : s == "slDLSSGGetState"		 ? (void *)fgState
		 : s == "slDLSSGSetOptions"		 ? (void *)fgSet
		 : s == "slReflexSetOptions"	 ? (void *)rxSet
		 : s == "slReflexSleep"			 ? (void *)rxSleep
		 : s == "slPCLSetMarker"		 ? (void *)pclMark
										 : nullptr;
	return fn ? Result::eOk : Result::eErrorMissingOrInvalidAPI;
}
EX HRESULT WINAPI MockFactory(UINT fl, REFIID i, void **o) {
	auto fn = (HRESULT(WINAPI *)(UINT, REFIID, void **))(void *)GetProcAddress(LoadLibraryA("dxgi.dll"),
																			   "CreateDXGIFactory2");
	return fn(fl, i, o);
}
EX HRESULT WINAPI MockDevice(IUnknown *a, D3D_FEATURE_LEVEL l, REFIID i, void **o) {
	auto fn = (HRESULT(WINAPI *)(IUnknown *, D3D_FEATURE_LEVEL, REFIID, void **))(void *)GetProcAddress(
		LoadLibraryA("d3d12.dll"), "D3D12CreateDevice");
	L("device made");
	return fn(a, l, i, o);
}
