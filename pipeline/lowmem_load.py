"""Load a Hunyuan3D single-file checkpoint without memory-mapping it or building fp32 copies in RAM.
Windows refused to map the 4.9 GB file (os error 1455, page file too small), so this reads each tensor
with plain file reads and builds the modules directly on the GPU in fp16."""
import json, struct, yaml, torch
from hy3dgen.shapegen.utils import smart_load_model
from hy3dgen.shapegen.pipelines import Hunyuan3DDiTFlowMatchingPipeline, instantiate_from_config

DT = {"F16": torch.float16, "BF16": torch.bfloat16, "F32": torch.float32}


def read_state(path, device):
    out = {}
    with open(path, "rb") as f:
        n = struct.unpack("<Q", f.read(8))[0]
        header = json.loads(f.read(n))
        base = 8 + n
        for key, meta in header.items():
            if key == "__metadata__":
                continue
            a, b = meta["data_offsets"]
            f.seek(base + a)
            buf = bytearray(f.read(b - a))
            t = torch.frombuffer(buf, dtype=DT[meta["dtype"]]).reshape(meta["shape"]) if b > a else torch.empty(meta["shape"], dtype=DT[meta["dtype"]])
            model_name = key.split(".")[0]
            out.setdefault(model_name, {})[key[len(model_name) + 1:]] = t.to(device, torch.float16)
    return out


def remap_dinov2(sd):
    """The checkpoint uses the old transformers Dinov2 names; transformers 5 renamed them and split the SwiGLU input."""
    out = {}
    for k, v in sd.items():
        if ".mlp.weights_in." in k:
            g, u = v.chunk(2, dim=0)  # old forward: x1, x2 = chunk(2); silu(x1) * x2
            out[k.replace(".weights_in.", ".gate_proj.")] = g.contiguous()
            out[k.replace(".weights_in.", ".up_proj.")] = u.contiguous()
            continue
        k = (k.replace(".attention.attention.query.", ".attention.q_proj.")
              .replace(".attention.attention.key.", ".attention.k_proj.")
              .replace(".attention.attention.value.", ".attention.v_proj.")
              .replace(".attention.output.dense.", ".attention.o_proj.")
              .replace(".mlp.weights_out.", ".mlp.down_proj."))
        out[k] = v
    return out


def load_pipeline(model_path, subfolder, device="cuda"):
    config_path, ckpt_path = smart_load_model(model_path, subfolder=subfolder, use_safetensors=True, variant="fp16")
    with open(config_path) as f:
        config = yaml.safe_load(f)
    ckpt = read_state(ckpt_path, "cpu")
    prev = torch.get_default_dtype()
    torch.set_default_dtype(torch.float16)
    try:
        with torch.device(device):
            model = instantiate_from_config(config["model"])
            model.load_state_dict(ckpt.pop("model"))
            vae = instantiate_from_config(config["vae"])
            vae.load_state_dict(ckpt.pop("vae"), strict=False)
            conditioner = instantiate_from_config(config["conditioner"])
            if "conditioner" in ckpt:
                conditioner.load_state_dict(remap_dinov2(ckpt.pop("conditioner")))
    finally:
        torch.set_default_dtype(prev)
    del ckpt
    torch.cuda.empty_cache()
    return Hunyuan3DDiTFlowMatchingPipeline(
        vae=vae, model=model, conditioner=conditioner,
        scheduler=instantiate_from_config(config["scheduler"]),
        image_processor=instantiate_from_config(config["image_processor"]),
        device=device, dtype=torch.float16,
        from_pretrained_kwargs=dict(model_path=model_path, subfolder=subfolder, use_safetensors=True,
                                    variant="fp16", dtype=torch.float16, device=device))
