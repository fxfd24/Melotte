"""Tiny GGUF test data with a fixed reply x followed by EOS. No trained data."""
import struct
import sys
from pathlib import Path


def pack(code, *values):
    return struct.pack("<" + code, *values)


def string(value):
    data = value.encode("utf-8")
    return pack("Q", len(data)) + data


def array(item_type, values):
    return pack("IQ", item_type, len(values)) + b"".join(values)


def encode(items):
    return b"".join(string(key) + pack("I", kind) + value for key, kind, value in items)


def generate(path):
    tokens = ["<unk>", "<s>", "</s>"] + [f"<0x{i:02X}>" for i in range(256)] + ["▁", "x"]
    n = len(tokens)
    metadata = [
        ("general.architecture", 8, string("llama")),
        ("general.name", 8, string("Atleyra fixture")),
        ("llama.context_length", 4, pack("I", 4096)),
        ("llama.embedding_length", 4, pack("I", 32)),
        ("llama.block_count", 4, pack("I", 1)),
        ("llama.feed_forward_length", 4, pack("I", 64)),
        ("llama.attention.head_count", 4, pack("I", 1)),
        ("llama.attention.layer_norm_rms_epsilon", 6, pack("f", 1e-5)),
        ("llama.rope.dimension_count", 4, pack("I", 32)),
        ("tokenizer.ggml.model", 8, string("llama")),
        ("tokenizer.ggml.tokens", 9, array(8, list(map(string, tokens)))),
        ("tokenizer.ggml.scores", 9, array(6, [pack("f", 0)] * n)),
        ("tokenizer.ggml.token_type", 9, array(5, [pack("i", t) for t in
                                                  [2, 3, 3] + [6] * 256 + [1, 1]])),
        ("tokenizer.ggml.bos_token_id", 4, pack("I", 1)),
        ("tokenizer.ggml.eos_token_id", 4, pack("I", 2)),
        ("tokenizer.ggml.unknown_token_id", 4, pack("I", 0)),
    ]
    info, data = [], bytearray()

    def tensor(name, width=32, height=None, values=None):
        dims = [width] if height is None else [width, height]
        info.append(string(name + ".weight") + pack("I", len(dims)) +
                    pack("Q" * len(dims), *dims) + pack("IQ", 0, len(data)))
        if height is None:
            data.extend(pack("f", 1) * width)
        else:
            data.extend(bytes(4 * width * height) if values is None else values)
        assert len(data) % 32 == 0

    # A one-layer identity model distinguishes just two cases. The final
    # input token selects x, and x selects the end-of-sequence token.
    embeddings, output = bytearray(n * 128), bytearray(n * 128)
    for i in range(n):
        struct.pack_into("<f", embeddings, i * 128 + (4 if i == n - 1 else 0), 1)
    struct.pack_into("<f", output, (n - 1) * 128, 100)
    struct.pack_into("<f", output, 2 * 128 + 4, 100)
    tensor("token_embd", 32, n, embeddings)
    tensor("output_norm")
    tensor("output", 32, n, output)
    tensor("blk.0.attn_norm")
    for proj in ("q", "k", "v", "output"):
        tensor("blk.0.attn_" + proj, 32, 32)
    tensor("blk.0.ffn_norm")
    tensor("blk.0.ffn_gate", 32, 64)
    tensor("blk.0.ffn_up", 32, 64)
    tensor("blk.0.ffn_down", 64, 32)
    header = b"GGUF" + pack("IQQ", 3, len(info), len(metadata)) + encode(metadata) + b"".join(info)
    with path.open("xb") as file:
        file.write(header + bytes(-len(header) % 32) + data)


if __name__ == "__main__":
    generate(Path(sys.argv[1]))
