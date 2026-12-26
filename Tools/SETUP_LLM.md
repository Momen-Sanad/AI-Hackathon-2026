# The large language model, only for the comparison

**The game does not need this any more.** Since 24 December our own small model writes the record (`Tools/ScribeTraining`).
These steps are only for `Tools/ScribeBench`, which lets a large model write the same record.

Windows, NVIDIA RTX 4060 (8 GB). Everything big goes on **D:**. Do this once, with internet. After that the game never needs it.
Without any of this the game still works: the record then comes from the templates.

Run the commands in PowerShell, one at a time.

## 1. Say where the models go, before installing

```powershell
New-Item -ItemType Directory -Force D:\Ollama\models
```
```powershell
[Environment]::SetEnvironmentVariable("OLLAMA_MODELS", "D:\Ollama\models", "User")
```

## 2. Install Ollama on D:

Download `OllamaSetup.exe` (about 2.1 GB) from https://ollama.com/download/windows into Downloads. Then:

```powershell
Start-Process -Wait "$env:USERPROFILE\Downloads\OllamaSetup.exe" -ArgumentList '/DIR="D:\Ollama\app"'
```

If Ollama was already running, right-click its icon near the clock, choose **Quit Ollama**, and start it again from the Start menu.
It only reads `OLLAMA_MODELS` when it starts. Then **open a new PowerShell window**.

## 3. Download the model (3.3 GB)

```powershell
ollama pull qwen3.5:4b
```
```powershell
ollama list
```
```powershell
Get-ChildItem D:\Ollama\models
```

The last command must show `blobs` and `manifests`. If it is empty, the models went to C:. Quit Ollama, check step 1, start it again.

**No time to download?** Copy the folder `llm-test\models` from laptop 2 to `D:\Ollama\models` with a USB stick, and restart Ollama.
The files are the same.

## 4. Check it with the internet off

Turn on airplane mode, then:

```powershell
ollama run qwen3.5:4b --think=false "Write one short sentence about grain."
```

The first answer can take over a minute. It must answer. Leave airplane mode on for step 5.

## 5. Run the 20 games

You need the .NET SDK (8 or newer) and the 20 example games. Copy the `examples` folder of the kit next to the Unity project, and run
this **in the Unity project folder**, the one that contains `Assets` and `Tools`:

```powershell
dotnet run -c Release --project Tools/ScribeBench -- ../examples qwen3.5:4b Tools/ScribeBench/out
```

It prints every line, who wrote it and why Ma'at replaced one, and ends with a `SUMMARY`. On laptop 2 it was:

> 20 games, 120 lines, 111 by the model, 9 replaced by Ma'at, 0 games without an answer, seconds: median 3.2, slowest 3.8

The very first start took 45 seconds, and the first answer more than 40 more: the graphics card prepares itself once. Later starts took
1 to 14 seconds. That was an RTX 5070 Ti laptop with 12 GB, so expect the 4060 to be slower. **What matters: "0 games without an answer", and the slowest time
well below 10 seconds.** Then run it once more **while the game is open in Unity**, because both share the 8 GB.

Delete `Tools/ScribeBench/bin`, `obj` and `out` afterwards if you like. Unity ignores the `Tools` folder.

## If something is wrong

| What you see | What to do |
|---|---|
| `... is not there. Every record will be the fallback.` | Ollama is not running, or the model has another name: `ollama list` |
| Every game says `TimeoutException` | Look at `ollama ps`. If it does not say `100% GPU`, the model does not fit beside Unity. Close other programs, or live with the templates |
| Only the first record is slow | The model was still loading. The game must call `WarmUp()` early (see `DELIVERY.md`) |
| Port 11434 is taken | Ollama already runs. That is fine |

## On the day

1. Start Ollama **before** the game. It starts with Windows by itself after a normal install.
2. **Play once up to the stone.** The first answer after installing is very slow, and this gets it out of the way. It stays in memory for 30 minutes after each use.
3. No internet is needed. If Ollama fails, the player still gets a complete, true record.
