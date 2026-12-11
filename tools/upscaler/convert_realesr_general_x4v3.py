#!/usr/bin/env python3
"""Converts the official Real-ESRGAN realesr-general-x4v3 weights to the ncnn model the launcher downloads.

Purpose: Refii's neural texture upscaler (src/upscaler, ncnn + Vulkan) loads an ncnn .param/.bin
pair. Releases ship no weights; the launcher's Manage Models dialog downloads this pair from the
project's GitHub release, with each file's URL and SHA-256 pinned in
Godot/src/launcher/settings/UpscalerModelCatalog.cs. This script makes that pair from the
upstream PyTorch checkpoint and prints the values to paste there.

Licence: the weights and the SRVGGNetCompact architecture below are from Real-ESRGAN
(https://github.com/xinntao/Real-ESRGAN), BSD-3-Clause, Copyright (c) 2021 Xintao Wang. The licence
text is copied beside the output as LICENSE-Real-ESRGAN.txt.

Usage:
    pip install torch pnnx numpy
    python3 tools/upscaler/convert_realesr_general_x4v3.py --out DIR [--pth PATH]

Without --pth the checkpoint is downloaded into DIR. Tested with torch 2.15.0 and pnnx 20261020.
"""

import argparse
import hashlib
import shutil
import sys
import tempfile
import urllib.request
from pathlib import Path

NAME = "realesr-general-x4v3"
PTH_URL = "https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesr-general-x4v3.pth"
PTH_SHA256 = "8dc7edb9ac80ccdc30c3a5dca6616509367f05fbc184ad95b731f05bece96292"
ROOT = Path(__file__).resolve().parents[2]
LICENCE = ROOT / "tools/licenses/texts/Real-ESRGAN-LICENSE.txt"


def sha256(path):
    """The file's SHA-256 as lower-case hex."""
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def fetch_checkpoint(out_dir):
    """Downloads the official checkpoint into out_dir (once) and returns its path."""
    path = out_dir / (NAME + ".pth")
    if not path.exists():
        print(f"downloading {PTH_URL}")
        part = path.with_suffix(".pth.part")
        with urllib.request.urlopen(PTH_URL) as response, open(part, "wb") as stream:
            shutil.copyfileobj(response, stream)
        part.replace(path)
    return path


def build_network(torch):
    """SRVGGNetCompact as realesr-general-x4v3 uses it.

    Architecture from Real-ESRGAN (realesrgan/archs/srvgg_arch.py, BSD-3-Clause, Copyright (c) 2021
    Xintao Wang): num_in_ch=3, num_out_ch=3, num_feat=64, num_conv=32, upscale=4, PReLU.
    The layer order must match upstream exactly, since the checkpoint's keys are body.<index>.
    """
    nn = torch.nn
    functional = torch.nn.functional

    class SRVGGNetCompact(nn.Module):
        def __init__(self, num_in_ch=3, num_out_ch=3, num_feat=64, num_conv=32, upscale=4):
            super().__init__()
            self.upscale = upscale
            self.body = nn.ModuleList()
            self.body.append(nn.Conv2d(num_in_ch, num_feat, 3, 1, 1))
            self.body.append(nn.PReLU(num_parameters=num_feat))
            for _ in range(num_conv):
                self.body.append(nn.Conv2d(num_feat, num_feat, 3, 1, 1))
                self.body.append(nn.PReLU(num_parameters=num_feat))
            self.body.append(nn.Conv2d(num_feat, num_out_ch * upscale * upscale, 3, 1, 1))
            self.upsampler = nn.PixelShuffle(upscale)

        def forward(self, x):
            out = x
            for layer in self.body:
                out = layer(out)
            out = self.upsampler(out)
            # The network learns the residual over a nearest-neighbour upscale.
            return out + functional.interpolate(x, scale_factor=self.upscale, mode="nearest")

    return SRVGGNetCompact()


def check_param(param_path):
    """Stops unless the graph takes in0, gives out0, and upscales by a scale factor (any image size)."""
    lines = param_path.read_text().splitlines()
    has_input = any(line.split()[:1] == ["Input"] and " in0 " in f" {line} " for line in lines)
    has_output = any(" out0" in f" {line}" for line in lines)
    has_interp = any(line.split()[:1] == ["Interp"] and "1=4.0" in line and "2=4.0" in line for line in lines)
    if not (has_input and has_output and has_interp):
        sys.exit(
            f"{param_path} is not the expected graph (Input in0: {has_input}, out0: {has_output}, "
            f"Interp 1=4.0 2=4.0: {has_interp}); check the torch and pnnx versions")


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", required=True, type=Path, help="directory for the model, licence and SHA256SUMS")
    parser.add_argument("--pth", type=Path, help="the realesr-general-x4v3.pth checkpoint (downloaded when omitted)")
    args = parser.parse_args()

    import torch
    import pnnx

    out_dir = args.out.resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    pth = args.pth.resolve() if args.pth else fetch_checkpoint(out_dir)
    actual = sha256(pth)
    if actual != PTH_SHA256:
        sys.exit(f"{pth} has SHA-256 {actual}, expected {PTH_SHA256}; not the official checkpoint")

    net = build_network(torch)
    state = torch.load(str(pth), map_location="cpu", weights_only=True)
    if "params" in state:
        state = state["params"]
    net.load_state_dict(state, strict=True)
    net.eval()

    with tempfile.TemporaryDirectory(prefix="refii-realesr-") as work:
        # pnnx writes several side files next to the .pt, so it runs in a throwaway directory.
        # The SECOND input shape is what makes the ncnn graph take any image size: pnnx then
        # writes `Interp ... 1=4.0 2=4.0` (a scale factor) instead of a fixed output size.
        traced = Path(work) / "realesr.pt"
        pnnx.export(net, str(traced), (torch.rand(1, 3, 64, 64),), (torch.rand(1, 3, 96, 80),))

        param = out_dir / (NAME + ".param")
        weights = out_dir / (NAME + ".bin")
        shutil.copyfile(Path(work) / "realesr.ncnn.param", param)
        shutil.copyfile(Path(work) / "realesr.ncnn.bin", weights)

    check_param(param)
    shutil.copyfile(LICENCE, out_dir / "LICENSE-Real-ESRGAN.txt")

    sums = []
    for path in (param, weights):
        digest = sha256(path)
        sums.append(f"{digest}  {path.name}")
        print(f"{path.name}: {path.stat().st_size} bytes, SHA-256 {digest}")
    (out_dir / "SHA256SUMS").write_text("\n".join(sums) + "\n")

    print("\nPaste into Godot/src/launcher/settings/UpscalerModelCatalog.cs (replace OWNER/REPO with the release's):")
    print(f'    Param: new UpscalerModelFile("https://github.com/OWNER/REPO/releases/download/upscaler-models-v1/{param.name}", "{sha256(param)}")')
    print(f'    Bin:   new UpscalerModelFile("https://github.com/OWNER/REPO/releases/download/upscaler-models-v1/{weights.name}", "{sha256(weights)}")')


if __name__ == "__main__":
    main()
