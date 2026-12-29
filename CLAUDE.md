# Agent instructions

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod repo in the Meitou-Modding-Ecosystem org. GPL-3.0-or-later.
`CLAUDE.md` is canonical; keep `AGENTS.md` identical. Everything above `## This repo

This repository builds the standalone **Stealth Rebalanced** code mod.

- Mod folder and assembly: `StealthRebalanced/`; tests: `StealthRebalanced.Tests/`; slug: `stealth-rebalanced`.
- Mod ID: `stealth.rebalanced`. No GutenStructure gameplay framework dependency is declared in `meitou.lock.json`.
- The mod currently loads translations and the standard What's New settings. It does not register a world system or alter runtime stealth, crime, theft, lockpicking, knockout or guard-perception behavior.
- `StealthRebalanced/Rules/SuspicionModel.cs` is a pure deterministic design model. It is not connected to Meitou simulation and its coefficients are provisional.
- `DetectionOutcome` describes proposed conceptual states only. A confirmed crime must come from a verified crime event or rule, never from suspicion alone.

Project constraints:

- Remain independent of UWE. Other mods may be design references, never required dependencies or sources of copied assets/data.
- Do not invent hooks. Crime observers and goods-taken observers are not general player-to-guard detection callbacks.
- Before adding runtime behavior, verify the exact member against the pinned engine source and document callback timing, threading, mutation rules and tests.
- Do not claim a mechanic is implemented until CI and relevant in-game scenarios pass.
