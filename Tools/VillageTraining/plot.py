"""Draws learning_curve.png from learning_curve.csv. Run: uv run --with matplotlib python Tools/VillageTraining/plot.py"""
import csv
from pathlib import Path
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

here = Path(__file__).parent
rows = [r for r in csv.DictReader(open(here / "learning_curve.csv")) if r["rules"] == "game"]
flat = {r["run"]: float(r["hunger"]) for r in rows if r["games"] == ""}
runs = {}
for r in rows:
    if r["games"] and int(r["games"]) > 0:
        runs.setdefault(r["run"], []).append((int(r["games"]), float(r["hunger"])))
games = [g for g, _ in runs["1"]]
mean = [sum(run[i][1] for run in runs.values()) / len(runs) for i in range(len(games))]

INK, SOFT, GRID, BLUE = "#0b0b0b", "#52514e", "#e6e5e0", "#2a78d6"
plt.rcParams.update({"font.family": ["Segoe UI", "Open Sans", "Liberation Sans", "DejaVu Sans"], "font.size": 13, "text.color": INK})
fig, ax = plt.subplots(figsize=(11, 6.2), dpi=160, facecolor="#fcfcfb")
ax.set_facecolor("#fcfcfb")
for run in runs.values():
    ax.plot(*zip(*run), color=BLUE, lw=1, alpha=.3, solid_capstyle="round")
ax.plot(games, mean, color=BLUE, lw=2.5, solid_capstyle="round")
end = games[-1] * 1.15
for name, dash in (("random", (0, (2, 3))), ("hand-written", (0, (7, 3)))):
    ax.axhline(flat[name], color=SOFT, lw=1.5, ls=dash)
ax.text(end, flat["random"], f"Random  {flat['random']:.3f}", va="center", color=SOFT)
ax.text(end, flat["hand-written"] + .012, f"Our numbers  {flat['hand-written']:.3f}", va="center", color=SOFT)
ax.text(end, mean[-1] - .012, f"Learned  {mean[-1]:.3f}", va="center", color=INK, weight="bold")
ax.set_xscale("log")
ax.set_xlim(games[0], games[-1])
ax.set_ylim(0, .75)
ax.set_xticks([25, 100, 400, 1000, 4000, 10000, 40000], ["25", "100", "400", "1,000", "4,000", "10,000", "40,000"])
ax.minorticks_off()
ax.grid(axis="y", color=GRID, lw=1)
ax.set_axisbelow(True)
for side in ax.spines.values():
    side.set_visible(False)
ax.tick_params(length=0, colors=SOFT, pad=8)
ax.set_xlabel("Training games (log scale)", color=SOFT, labelpad=10)
ax.set_ylabel("Average hunger, 0 to 1 (lower is better)", color=SOFT, labelpad=10)
fig.subplots_adjust(left=.08, right=.80, top=.83, bottom=.17)
fig.text(.03, .94, "Villagers learn from their own days, each other and the village", size=19, weight="bold")
fig.text(.03, .885, "They pass our hand-written numbers after about 200 games, by a small margin", size=13, color=SOFT)
fig.text(.03, .025, "Thick line: mean of 5 training runs (thin lines). Checked on 200 games not used in training. "
         "Simulation; the rule that pay follows a strike is our assumption.", size=10, color=SOFT)
fig.savefig(here / "learning_curve.png")
