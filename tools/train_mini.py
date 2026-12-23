"""Rebuild Orbit Mini with Python 3 and numpy. The application only needs the binary."""
import os
for variable in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS"):
    os.environ[variable] = "1"

import re
import struct
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[1] / "models"
SIZES = (3, 4)
HIDDEN = 36
rng = np.random.default_rng(42)


def features(phrase):
    result = {}
    phrase = re.sub(r"[0-9]+", "0", phrase.lower().replace("ё", "е"))
    for token in re.findall("[а-яa-z0-9]+", phrase):
        result[token] = 2.
        token = "^" + token + "$"
        for n in SIZES:
            for i in range(len(token) - n + 1):
                result["." + token[i:i+n]] = 1.
    return result


labels, examples = [], []
for line in (ROOT / "phrases.txt").read_text(encoding="utf-8").splitlines():
    if not line.strip() or line.startswith("#"):
        continue
    label, *phrases = map(str.strip, line.split("|"))
    labels.append(label)
    examples.extend((features(p), len(labels) - 1) for p in phrases)
vocab = sorted(set(k for tokens, _ in examples for k in tokens))
idx = {key: i for i, key in enumerate(vocab)}
X = np.zeros((len(examples), len(vocab)), dtype=np.float32)
for row, (tokens, _) in enumerate(examples):
    for token, weight in tokens.items():
        X[row, idx[token]] = weight
X /= np.linalg.norm(X, axis=1, keepdims=True)
Y = np.eye(len(labels), dtype=np.float32)[[label for _, label in examples]]
params = [rng.normal(0, .08, (X.shape[1], HIDDEN)).astype("f"), np.zeros(HIDDEN, "f"),
          rng.normal(0, .16, (HIDDEN, len(labels))).astype("f"), np.zeros(len(labels), "f")]
m, v = [[np.zeros_like(p) for p in params] for _ in range(2)]
W, b, U, c = params
for t in range(1, 161):
    # Masked features simulate missing words and imperfect speech recognition.
    sample = X * (rng.random(X.shape, dtype=np.float32) > .14) / .86
    hidden = np.maximum(0, sample @ W + b)
    logits = hidden @ U + c
    e = np.exp(logits - logits.max(axis=1, keepdims=True))
    error = (e / e.sum(axis=1, keepdims=True) - Y) / len(Y)
    delta = (error @ U.T) * (hidden > 0)
    grads = [sample.T @ delta, delta.sum(axis=0), hidden.T @ error, error.sum(axis=0)]
    for k, g in enumerate(grads):
        m[k] = .9*m[k] + .1*g
        v[k] = .999*v[k] + .001*g*g
        params[k] -= .026 * (m[k]/(1-.9**t)) / (np.sqrt(v[k]/(1-.999**t)) + 1e-8)

path = ROOT / "orbit-mini.bin"
with path.open("wb") as stream:
    stream.write(struct.pack("<4sHHH", b"OM01", len(vocab), HIDDEN, len(labels)))
    for s in vocab + labels:
        data = s.encode()
        stream.write(bytes([len(data)]) + data)
    for p in params:
        scale = np.max(np.abs(p)) / 127.
        stream.write(struct.pack("<f", scale))
        q = np.round(p / scale).astype("i1")
        stream.write(q.tobytes())
        p[:] = q * scale

prediction = (np.maximum(0, X @ W + b) @ U + c).argmax(axis=1)
print(f"{len(examples)} examples, {len(labels)} intents, {len(vocab)} features, {path.stat().st_size} bytes")
print(f"Training accuracy after quantization: {(prediction == Y.argmax(axis=1)).mean():.1%}")
