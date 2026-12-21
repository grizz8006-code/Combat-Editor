MEITOU COMBAT EDITOR 1.4.3
Requires Meitou Client 0.42.0 or later. Loader tested on 0.43.1.

Extract Meitou Combat Editor into Kenshi\mods. Load it last, after animation packs and compatibility patches. No additional animation packs are required.

Upgrading from Meitou Combat Styles
Close Meitou. Copy styles.json from your old folder into Meitou Combat Editor to retain presets, fighter settings and global ranges. Move the old mod folder outside Kenshi\mods. Both names share the same internal mod ID. Keep a separate backup of styles.json and exclude it from Workshop uploads.

Select a squad member and press Alt+F7. Click a portrait to switch fighters. Filter by weapon or mod. Allow Filtered and Block Filtered affect all matching pages. Blocking every eligible move prevents normal melee attacks. Presets copy personal exclusions. Reset Fighter clears personal exclusions and personal range edits while retaining global edits.

Preview an attack and drag with the middle mouse button to rotate. Opponent shows a stationary copy in a vanilla guard stance. Preview models use simplified shading. Unsupported equipment may be omitted. Spacing estimates can differ from gameplay.

Edit Range changes the next melee selection for the selected fighter in steps of 0.5. Cancel or switch moves to discard the trial. Save for All applies the range to all users of that technique, including enemies, across saves. Reset then Save for All restores the original range. Skill requirements still apply.


Martial arts range

The editor follows the active Meitou fixPunchReach option. For an eligible unarmed technique, a negative distance strictly between -100 and zero becomes positive while the option is on. This includes existing saved overrides. Turning the option off restores their signed values. Changing the option cancels any preview trial. Weapon-only offsets retain their sign. Reset followed by Save for All removes the override and returns the technique to Meitou's current default.
