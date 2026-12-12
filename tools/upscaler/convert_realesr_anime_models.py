#!/usr/bin/env python3
"""Converts the official Real-ESRGAN anime weights to the ncnn models the launcher downloads.

Sibling of convert_realesr_general_x4v3.py (same method, same pinned versions). Two models:

  realesr-animevideov3-x4       SRVGGNetCompact, 16 convs (small, fast; drawn/painted art)
  realesrgan-x4plus-anime-6b    RRDBNet with 6 blocks (slower, best quality on painted art)

The installed names carry "x4" because src/upscaler reads the model scale from the file name
(ModelScale() in upscaler.cpp).

Licence: weights and architectures are from Real-ESRGAN (https://github.com/xinntao/Real-ESRGAN),
BSD-3-Clause, Copyright (c) 2021 Xintao Wang. The licence text is copied beside the output.

Usage:
    pip install torch pnnx numpy
    python3 tools/upscaler/convert_realesr_anime_models.py --out DIR [--only NAME]

Checkpoints are downloaded into DIR/_weights from github.com release URLs and checked against
the SHA-256 pinned below. Tested with torch 2.15.0 and pnnx 20261020.
"""

import argparse
import hashlib
import shutil
import sys
import tempfile
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LICENCE = ROOT / "tools/licenses/texts/Real-ESRGAN-LICENSE.txt"

MODELS = {
    "realesr-animevideov3-x4": {
        "url": "https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesr-animevideov3.pth",
        "sha256": "b8a8376811077954d82ca3fcf476f1ac3da3e8a68a4f4d71363008000a18b75d",
        "arch": "srvgg",
    },
    "realesrgan-x4plus-anime-6b": {
        "url": "https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.2.4/RealESRGAN_x4plus_anime_6B.pth",
        "sha256": "f872d837d3c90ed2e05227bed711af5671a6fd1c9f7d7e91c911a61f155e99da",
        "arch": "rrdb",
    },
}


def sha256(path):
    """The file's SHA-256 as lower-case hex."""
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def fetch_checkpoint(url, weights_dir):
    """Downloads the official checkpoint (once) and returns its path."""
    path = weights_dir / url.rsplit("/", 1)[1]
    if not path.exists():
        print(f"downloading {url}")
        part = path.with_suffix(".part")
        with urllib.request.urlopen(url) as response, open(part, "wb") as stream:
            shutil.copyfileobj(response, stream)
        part.replace(path)
    return path


def build_srvgg(torch, num_conv):
    """SRVGGNetCompact (realesrgan/archs/srvgg_arch.py): 64 features, PReLU, x4, nearest residual."""
    nn = torch.nn
    functional = torch.nn.functional

    class SRVGGNetCompact(nn.Module):
        def __init__(self, num_in_ch=3, num_out_ch=3, num_feat=64, upscale=4):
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
            return out + functional.interpolate(x, scale_factor=self.upscale, mode="nearest")

    return SRVGGNetCompact()


def build_rrdb(torch, num_block):
    """RRDBNet (basicsr/archs/rrdbnet_arch.py), scale 4: 64 features, 32 growth channels."""
    nn = torch.nn
    functional = torch.nn.functional

    class ResidualDenseBlock(nn.Module):
        def __init__(self, num_feat=64, num_grow_ch=32):
            super().__init__()
            self.conv1 = nn.Conv2d(num_feat, num_grow_ch, 3, 1, 1)
            self.conv2 = nn.Conv2d(num_feat + num_grow_ch, num_grow_ch, 3, 1, 1)
            self.conv3 = nn.Conv2d(num_feat + 2 * num_grow_ch, num_grow_ch, 3, 1, 1)
            self.conv4 = nn.Conv2d(num_feat + 3 * num_grow_ch, num_grow_ch, 3, 1, 1)
            self.conv5 = nn.Conv2d(num_feat + 4 * num_grow_ch, num_feat, 3, 1, 1)
            self.lrelu = nn.LeakyReLU(negative_slope=0.2, inplace=True)

        def forward(self, x):
            x1 = self.lrelu(self.conv1(x))
            x2 = self.lrelu(self.conv2(torch.cat((x, x1), 1)))
            x3 = self.lrelu(self.conv3(torch.cat((x, x1, x2), 1)))
            x4 = self.lrelu(self.conv4(torch.cat((x, x1, x2, x3), 1)))
            x5 = self.conv5(torch.cat((x, x1, x2, x3, x4), 1))
            return x5 * 0.2 + x

    class RRDB(nn.Module):
        def __init__(self, num_feat, num_grow_ch=32):
            super().__init__()
            self.rdb1 = ResidualDenseBlock(num_feat, num_grow_ch)
            self.rdb2 = ResidualDenseBlock(num_feat, num_grow_ch)
            self.rdb3 = ResidualDenseBlock(num_feat, num_grow_ch)

        def forward(self, x):
            out = self.rdb3(self.rdb2(self.rdb1(x)))
            return out * 0.2 + x

    class RRDBNet(nn.Module):
        def __init__(self, num_in_ch=3, num_out_ch=3, num_feat=64, num_grow_ch=32):
            super().__init__()
            self.conv_first = nn.Conv2d(num_in_ch, num_feat, 3, 1, 1)
            self.body = nn.Sequential(*[RRDB(num_feat, num_grow_ch) for _ in range(num_block)])
            self.conv_body = nn.Conv2d(num_feat, num_feat, 3, 1, 1)
            self.conv_up1 = nn.Conv2d(num_feat, num_feat, 3, 1, 1)
            self.conv_up2 = nn.Conv2d(num_feat, num_feat, 3, 1, 1)
            self.conv_hr = nn.Conv2d(num_feat, num_feat, 3, 1, 1)
            self.conv_last = nn.Conv2d(num_feat, num_out_ch, 3, 1, 1)
            self.lrelu = nn.LeakyReLU(negative_slope=0.2, inplace=True)

        def forward(self, x):
            feat = self.conv_first(x)
            feat = feat + self.conv_body(self.body(feat))
            feat = self.lrelu(self.conv_up1(functional.interpolate(feat, scale_factor=2, mode="nearest")))
            feat = self.lrelu(self.conv_up2(functional.interpolate(feat, scale_factor=2, mode="nearest")))
            return self.conv_last(self.lrelu(self.conv_hr(feat)))

    return RRDBNet()


def check_param(param_path):
    """Stops unless the graph takes in0, gives out0, and upscales by a scale factor (any image size)."""
    lines = param_path.read_text().splitlines()
    has_input = any(line.split()[:1] == ["Input"] and " in0 " in f" {line} " for line in lines)
    has_output = any(" out0" in f" {line}" for line in lines)
    has_interp = any(line.split()[:1] == ["Interp"] and (("1=2.0" in line and "2=2.0" in line) or ("1=4.0" in line and "2=4.0" in line)) for line in lines)
    if not (has_input and has_output and has_interp):
        sys.exit(f"{param_path} is not the expected graph (in0: {has_input}, out0: {has_output}, "
                 f"Interp with a scale factor: {has_interp}); check the torch and pnnx versions")


def convert(name, spec, out_dir, weights_dir, torch, pnnx, pth=None):
    pth = pth.resolve() if pth else fetch_checkpoint(spec["url"], weights_dir)
    actual = sha256(pth)
    if actual != spec["sha256"]:
        sys.exit(f"{pth} has SHA-256 {actual}, expected {spec['sha256']}; not the official checkpoint")
    print(f"{pth.name}: SHA-256 {actual} (official)")

    net = build_srvgg(torch, 16) if spec["arch"] == "srvgg" else build_rrdb(torch, 6)
    state = torch.load(str(pth), map_location="cpu", weights_only=True)
    for key in ("params_ema", "params"):
        if key in state:
            state = state[key]
            break
    net.load_state_dict(state, strict=True)
    net.eval()

    with tempfile.TemporaryDirectory(prefix="refii-realesr-") as work:
        # The SECOND input shape makes the ncnn graph take any image size (see the sibling script).
        traced = Path(work) / "realesr.pt"
        pnnx.export(net, str(traced), (torch.rand(1, 3, 64, 64),), (torch.rand(1, 3, 96, 80),))
        param = out_dir / (name + ".param")
        weights = out_dir / (name + ".bin")
        shutil.copyfile(Path(work) / "realesr.ncnn.param", param)
        shutil.copyfile(Path(work) / "realesr.ncnn.bin", weights)

    check_param(param)
    return [param, weights]


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", required=True, type=Path, help="directory for the models, licence and SHA256SUMS")
    parser.add_argument("--pth", type=Path, help="offline: the checkpoint for --only's model (still SHA-256 checked)")
    parser.add_argument("--only", choices=sorted(MODELS), help="convert just this model")
    args = parser.parse_args()

    if args.pth and not args.only:
        sys.exit("--pth needs --only NAME")
    import torch
    import pnnx

    out_dir = args.out.resolve()
    weights_dir = out_dir / "_weights"
    weights_dir.mkdir(parents=True, exist_ok=True)

    sums = []
    for name, spec in MODELS.items():
        if args.only and args.only != name:
            continue
        for path in convert(name, spec, out_dir, weights_dir, torch, pnnx, args.pth):
            digest = sha256(path)
            sums.append(f"{digest}  {path.name}")
            print(f"{path.name}: {path.stat().st_size} bytes, SHA-256 {digest}")
    shutil.copyfile(LICENCE, out_dir / "LICENSE-Real-ESRGAN.txt")
    (out_dir / "SHA256SUMS").write_text("\n".join(sums) + "\n")


if __name__ == "__main__":
    main()
