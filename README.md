# Meitou Combat Editor

Choose which melee attacks each squad member can use, preview techniques against an equipped opponent, and adjust attack ranges in Kenshi.

## Install

1. Open **Releases** on the repository page. Download the asset ending in **_Full.zip** for the version you want.
2. Close Meitou. Extract the **Meitou Combat Editor** folder into **Kenshi/mods**. The .mod file should sit directly inside that folder.
3. Enable the mod in Meitou Client and load it last, after animation packs, balance mods and compatibility patches.

Requires Meitou Client 0.42.0 or newer with code mods enabled. The loader was tested on 0.43.1. Future API changes may affect compatibility. Vanilla Kenshi animations work without extra animation packs.

**Upgrading from Meitou Combat Styles?** Copy styles.json to the new folder and disable the old copy. Both versions use the same internal ID. Back up your settings before updating.

## Play

Select a squad member and press **Alt + F7**. Click another portrait to switch fighters.

- Filter by weapon or source mod. Allow Filtered and Block Filtered affect all matching pages. Blocking every eligible move prevents normal melee attacks. Skill and weapon requirements still apply.
- Save a named preset to copy personal attack exclusions between fighters.
- Open Preview to play, pause, step or slow down a move. Drag with the middle mouse button to orbit. Toggle Opponent for a stationary copy in a vanilla fighting stance.
- Edit Range changes the next melee selection for the selected fighter in steps of 0.5. Cancel or switch moves to discard the trial.

**Save for All affects allies and enemies across saves.** To undo a global edit, choose Reset in the range editor and then Save for All. Reset Fighter clears personal overrides and exclusions only.

Settings live in styles.json beside the DLL. Characters with matching IDs across saves share personal settings. Imports can change those IDs. Opponent spacing is approximate, and some equipment or custom bodies may render differently from gameplay.

## Development

See [Build and test](docs/BUILD.md), [Release checklist](docs/RELEASE.md) and [Change history](CHANGELOG.md). The source package excludes game assets, client assemblies, saved preferences and compiled releases.

## Martial arts range

The editor follows the active Meitou fixPunchReach option. For an eligible unarmed technique, a negative distance strictly between -100 and zero becomes positive while the option is on. This includes existing saved overrides. Turning the option off restores their signed values. Changing the option cancels any preview trial. Weapon-only offsets retain their sign. Reset followed by Save for All removes the override and returns the technique to Meitou's current default.
