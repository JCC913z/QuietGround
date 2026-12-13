# Quiet Ground

Quiet Ground gives you time to gather resources after clearing hostile creatures.
Each qualifying death creates a shared, temporary area that suppresses ordinary
hostile spawn attempts. This is a private beta for a modded Valheim world.

Source: [JCC913z/QuietGround](https://github.com/JCC913z/QuietGround).

## Gameplay

- Default radius: **100 meters**, measured horizontally from the death position.
  Elevation does not change the distance check.
- Duration: **300 world seconds**. At normal speed this is about five real
  minutes. Sleep advances the world clock faster, so protection expires sooner
  in real time. Time with the world stopped does not use up protection.
- Protection belongs to the world and benefits everyone. The host decides the
  radius and expiry, including deaths reported by clients.
- Each death creates its own circle and deadline. Overlapping circles keep a
  position protected while at least one covering circle remains active.
- Existing creatures remain in the world and can walk into protected areas.
- A qualifying creature's death can trigger protection regardless of its killer.

Boars, deer, players, tamed creatures and bosses do not trigger protection.
Creatures without monster AI, neutral creatures that can be aggravated, and
creatures outside the selected hostile factions are also excluded. The same
prefab policy selects ordinary spawns to suppress. Aggressive animals are not
universally excluded; eligibility follows the AI and faction checks.

Raids bypass this filter. Local creature spawners such as nests and bone piles
use a separate spawning path and continue operating. An eligible creature killed
near one can still create protection against ordinary ambient spawns.

## Install or update

The host and every client must use **the same Quiet Ground version**. This also
applies when the host starts a world through Valheim's Start Server option.

1. Close Valheim on all participating computers.
2. Extract the installation ZIP into the active mod profile directory containing
   `BepInEx`. It installs `BepInEx/plugins/QuietGround/QuietGround.dll` and its
   documentation.
3. Replace the old DLL and remove any other active copies of Quiet Ground.
4. Start Valheim and check `BepInEx/LogOutput.log` for the version's startup line.

Use the profile selected by your Steam launch script. This may be outside the
Steam game directory. The plugin folder simply groups its files together.

To disable the mod, close Valheim and rename its DLL to
`QuietGround.dll.bu`, then restart. A modded host rejects a client with the mod
disabled. A version rejection can show Valheim/Jötunn's generic incompatible
version dialog; the Quiet Ground error in the log identifies the requirement.
Quiet Ground has no direct Jötunn dependency.

## Configuration

First launch creates `BepInEx/config/com.jcc913z.quietground.cfg`.

```ini
[Protection]
RadiusMeters = 100

[Logging]
VerboseLogging = false
```

The radius accepts 1–500 meters. The host's setting controls newly created
circles; restored circles retain their recorded radius and expiry. Clients use
the radii received from the host. Duration is fixed at 300 world seconds.

Logging is a local setting on each computer. With verbose logging off, Quiet
Ground still reports its startup summary, warnings and errors. Enable it for
detailed deaths, accepted/rejected eligibility, spawn decisions, network
handshakes, snapshots and checkpoint diagnostics. Restart Valheim after editing
either setting. Enable verbose logging on both machines when investigating a
multiplayer problem.

## Saves and backups

The host stores protection checkpoints under:

```text
BepInEx/config/QuietGround/<world-ID>/save-<save-number>.qg
```

Checkpoints accompany successful native world saves rather than every individual
death. Reloading a matching save restores original deadlines against its saved
world clock. The loader validates the world ID, save generation, saved clock and
checksum, and can try a matching backup checkpoint. A first run or a native save
made without the mod may have no matching checkpoint and starts without circles.

Back up or migrate this mod directory **alongside the corresponding native world
save**. Steam Cloud synchronization of the world does not automatically include
this separate local directory. After a crash, only protection included in the
last matching successful save can be restored. Old checkpoint generations are
currently retained.

## Build and make a private package

Requirements: a .NET SDK supporting this project's `netstandard2.1` target,
Valheim's managed assemblies, BepInEx 5, and the `zip` command.

If you already have a working `Environment.props`, keep it. Otherwise:

```bash
cp Environment.props.example Environment.props
```

Edit its two directories for your installation. `Environment.props` is ignored
by Git; game and BepInEx assemblies are referenced locally and are not included
in the package.

```bash
dotnet build -c Release
```

For the build plus installation ZIP:

```bash
bash scripts/package.sh
```

Output: `dist/QuietGround-0.5.1.zip`. The script checks that project and plugin
versions agree, builds Release, and packages only QuietGround.dll, README,
changelog and a LICENSE file if present. It includes no game assemblies,
configuration, world checkpoints or local build paths. It does not upload or
publish anything. Generated archives are ignored by Git.

The development desktop has built earlier versions with SDK 10.0.116. Its
existing System.Net.Http and System.IO.Compression reference-conflict warnings
are not addressed by this release.

## Validation and current limits

The gameplay and networking checks below were performed during development
through 0.5.0 using native Linux Valheim l-1.0.32, Unity 6000.0.85f2, and
BepInEx 5.4.23.5 / BepInExPack Valheim 5.4.2351. Two Kubuntu computers were
used, with Jenn hosting through Start Server.

| Check | Status |
| --- | --- |
| Solo ambient suppression, sleep acceleration, local spawner continues | Observed in game |
| Boar/deer and tamed-creature exclusion | Observed in game |
| Host/client deaths, shared circles, spawn blocking on both machines | Observed in game |
| Client rejoin and independent expiration | Observed in game |
| Native save/reload preserves remaining world-time duration | Observed in game |
| Matching 0.5.0 joins; older or disabled client rejected by 0.5.0 host | Observed in game |
| Modded client connecting to host with Quiet Ground disabled | Deferred; not tested in game |
| 0.5.1 DLL build, startup and logging toggle | Pending local verification |

Dedicated/headless servers, Windows, controlled raid/boss tests, injected save
failures and corrupted-checkpoint recovery have not been verified in game.
Custom creature AI or spawning systems from other mods may need additional
support. This beta intercepts ordinary SpawnSystem spawns; it does not provide a
general barrier against all sources of creatures.
