# Stealth Rebalanced

An independent stealth, infiltration and criminal-systems rebalance for Kenshi on MeitouClient.

The project does not depend on UWE. UWE and other Workshop mods are design references only; no third-party assets or records are bundled.

## Current state

This repository is an early technical prototype, not a finished gameplay mod.

- The Meitou entry point loads the mod's translations and the standard What's New settings.
- `SuspicionModel` is a deterministic, engine-independent calculation intended for future guard-suspicion work. Its coefficients are provisional and it is not called by the game.
- `DetectionOutcome` is a design vocabulary for separating suspicion, investigation, identification and confirmed crime. It is not wired to the simulation.
- No runtime world system or gameplay observer is registered yet. The current build does not rebalance guard detection, theft, pickpocketing, lockpicking, assassination or equipment.

See [the API audit](docs/API_AUDIT.md), [mechanics matrix](docs/MECHANICS_MATRIX.md) and [test plan](docs/TEST_PLAN.md) for implementation boundaries.

## Development

Clone with submodules:

```powershell
git clone --recurse-submodules https://github.com/DYLAN216/StealthRebalanced.git
```

Open `StealthRebalanced.slnx` in Visual Studio, or build and test with the .NET 11 SDK:

```powershell
dotnet build StealthRebalanced.slnx
dotnet test StealthRebalanced.Tests/StealthRebalanced.Tests.csproj
```

For game deployment and keeping the engine submodule current, follow [docs/play.md](docs/play.md) and [docs/local-development.md](docs/local-development.md). The official template's CI, RefCheck, beta package and release workflows remain in place.

## Branches

Development changes go through pull requests into `beta`. CI must pass before merging. Promote `beta` to `main`, then `main` to `release`, only after in-game validation and when the repository owner requests a release.

## Numbers

This mod currently claims no task-type or dialogue-code numbers.
