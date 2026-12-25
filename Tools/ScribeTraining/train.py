"""Trains the game's own small scribe from nothing and writes little_scribe.bytes.
Run: python Tools/ScribeTraining/train.py <folder with examples.txt> [minutes]
A decoder-only transformer. It learns notes -> line, from examples made by Program.cs and read by Ma'at."""
import re, struct, sys, time
from pathlib import Path
import torch
import torch.nn as nn
import torch.nn.functional as F

folder = Path(sys.argv[1])
minutes = float(sys.argv[2]) if len(sys.argv) > 2 else 10
WIDTH, HEADS, INNER, LAYERS, LONGEST = 96, 4, 256, 3, 112
torch.manual_seed(1)
torch.set_num_threads(2)
split = re.compile(r" ?[A-Za-z]+| ?\d+| ?[^\sA-Za-z\d]|\n").findall

rows = [line.rstrip("\n").split("\t") for line in open(folder / "examples.txt", encoding="utf-8")]
pairs = [(split(notes.replace("|", "\n")), split(line)) for notes, line in rows]
pieces = ["<end>", "<begin>"] + sorted({p for notes, line in pairs for p in notes + line})
ids = {p: i for i, p in enumerate(pieces)}
data = torch.zeros(len(pairs), LONGEST, dtype=torch.long)
target = torch.full((len(pairs), LONGEST), -100)
for row, (notes, line) in enumerate(pairs):
    text = [ids[p] for p in notes] + [1] + [ids[p] for p in line] + [0]
    data[row, :len(text)] = torch.tensor(text)
    # Only the line is learned, not the notes.
    target[row, len(notes):len(text) - 1] = torch.tensor(text[len(notes) + 1:])
length = (data != 0).sum(1) + 1
print(f"{len(pairs)} examples, {len(pieces)} pieces, longest {int(length.max())}")


class Layer(nn.Module):
    def __init__(self):
        super().__init__()
        self.norm1, self.norm2 = nn.LayerNorm(WIDTH), nn.LayerNorm(WIDTH)
        self.three, self.out = nn.Linear(WIDTH, 3 * WIDTH), nn.Linear(WIDTH, WIDTH)
        self.up, self.down = nn.Linear(WIDTH, INNER), nn.Linear(INNER, WIDTH)

    def forward(self, x):
        b, t, _ = x.shape
        q, k, v = (part.view(b, t, HEADS, WIDTH // HEADS).transpose(1, 2) for part in self.three(self.norm1(x)).chunk(3, -1))
        x = x + self.out(F.scaled_dot_product_attention(q, k, v, is_causal=True).transpose(1, 2).reshape(b, t, WIDTH))
        return x + self.down(F.relu(self.up(self.norm2(x))))


class Scribe(nn.Module):
    def __init__(self):
        super().__init__()
        self.embedding = nn.Embedding(len(pieces), WIDTH)
        self.positions = nn.Parameter(torch.randn(LONGEST, WIDTH) * 0.02)
        self.layers = nn.ModuleList(Layer() for _ in range(LAYERS))
        self.last = nn.LayerNorm(WIDTH)
        nn.init.normal_(self.embedding.weight, std=0.02)

    def forward(self, x):
        x = self.embedding(x) + self.positions[:x.shape[1]]
        for layer in self.layers:
            x = layer(x)
        return self.last(x) @ self.embedding.weight.T


model = Scribe()
print(sum(p.numel() for p in model.parameters()), "weights")
best = torch.optim.AdamW(model.parameters(), lr=2e-3, weight_decay=0.01)
begun, step, mean = time.time(), 0, None
while (share := (time.time() - begun) / 60 / minutes) < 1:
    for group in best.param_groups:
        group["lr"] = 2e-3 * min(1, (step + 1) / 200) * max(0.02, 1 - share)
    at = torch.randint(len(pairs), (128,))
    size = int(length[at].max())
    loss = F.cross_entropy(model(data[at, :size]).flatten(0, 1), target[at, :size].flatten())
    best.zero_grad()
    loss.backward()
    nn.utils.clip_grad_norm_(model.parameters(), 1)
    best.step()
    mean = loss.item() if mean is None else 0.98 * mean + 0.02 * loss.item()
    step += 1
    if step % 500 == 0:
        print(f"step {step}, {time.time() - begun:.0f} s, loss {mean:.4f}", flush=True)

with open(folder / "little_scribe.bytes", "wb") as file:
    def text(value):
        raw, size = value.encode("utf-8"), len(value.encode("utf-8"))
        while size >= 128:
            file.write(bytes([size & 127 | 128]))
            size >>= 7
        file.write(bytes([size]) + raw)
    file.write(b"SCRB")
    text("little scribe")
    file.write(struct.pack("<i", len(pieces)))
    for piece in pieces:
        text(piece)
    file.write(struct.pack("<4i", WIDTH, HEADS, INNER, LAYERS))
    values = [model.embedding.weight, model.positions]
    for layer in model.layers:
        for part in (layer.norm1, layer.three, layer.out, layer.norm2, layer.up, layer.down):
            values += [part.weight, part.bias]
    for value in values + [model.last.weight, model.last.bias]:
        file.write(value.detach().numpy().astype("<f4").tobytes())
print("saved after", step, "steps")
