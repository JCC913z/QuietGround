# Changelog

## 0.5.1

- Added a local `Logging.VerboseLogging` setting, off by default.
- Kept the startup summary and all warnings and errors visible.
- Moved detailed death, spawn, protection, network and save messages behind verbose logging.
- Added installation, configuration, persistence and test notes.
- Added a build-path example and a script for creating a private installation ZIP.

Gameplay, network messages and checkpoint format are unchanged from 0.5.0.
Exact version matching still requires 0.5.1 on every participating machine.

## 0.5.0

- Added matching-mod-version checks before world entry.
- Rejected clients with a missing or incompatible version handshake.

## 0.4.0

- Added protection checkpoints tied to successful native world saves.
- Restored original protection deadlines when loading a matching save.

## 0.3.0

- Added host-controlled shared protection areas and client snapshots.
- Added ordinary hostile spawn suppression and world-clock expiration.

## 0.2.x

- Added multiplayer handshakes and client-to-host death reports.

## 0.1.x

- Added plugin loading, death observation, creature filtering and the solo prototype.
