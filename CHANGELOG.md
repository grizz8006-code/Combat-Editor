# Change history

## v1.7.0

### Skill requirements
- Edit minimum and maximum skill for vanilla and modded attacks. Choose steps of 1, 5 or 10.
- Remove Skill Cap raises the maximum to 999 while keeping the minimum. A veteran can keep using a beginner technique.
- Save for Pawn changes one fighter. Save for Target applies to a world record or group. Save for All sets the shared default. Reset each scope independently.
- See skill limits, eligibility and saved overrides in the editor. A warning appears if every enabled attack in the selected category is known to fail its skill check or all are blocked.
- The chance report recalculates with edited skill limits under the latest matching combat conditions.
- Toggle Apply custom skill requirements in Meitou settings to return to original limits without deleting edits.

### Updating
Back up styles.json outside the mod folder before updating. Keep one enabled copy and load it after animation mods and compatibility patches. Requires Meitou Client 0.44.0 or later. Press Alt + F7, preview an attack and choose Edit Skill.

Existing blocks still apply. Passing the skill check alone does not guarantee an attack. Equipment, distance, injuries and other combat conditions still matter.

## v1.6.0 – Attack weights and personal overrides
- Edit Chance adjusts how often a move is chosen among enabled, eligible attacks with identical reach. The group keeps its total weight. Skill, equipment and limb checks still apply.
- The preview shows the selected move’s share within that group and its competitors after a matching combat check. Hover over the report for the full list.
- Save range and chance independently for everyone, one squad member or the selected world target. Specific overrides take priority. Separate reset buttons and persistent labels show which edits are saved.
- Meitou’s native mod settings can switch range and chance overrides on or off, disable live trials, show the opponent on open and hide the chance report. Recenter the editor or restore the five preferences without losing combat edits.

## Shorter martial arts reach in 1.5.2

Explicit martial arts range edits can go below zero. For unarmed-only moves the lower limit is minus half the loaded FISTS length. At the limit, only a zero gap qualifies. Previously saved negative overrides are also treated as intentional. Reset restores the client default with fixPunchReach respected. Attack toggles still apply independently.


## Range preview in 1.5.1

Base Range is the attack offset after client corrections. Effective Range adds half the weapon or natural weapon length. Estimated spacing includes both body footprints at standard scale. Negative offsets reduce reach until the spacing reaches its body-size minimum. Global edit marks a saved Save for All value. Target edit takes precedence when both are saved. Trials leave these indicators unchanged.


## 1.5.0

- Added live NPC search, class, faction and squad rules, animal technique editing and animal previews with a playable-race humanoid opponent.
- Added mouse-wheel preview zoom and target-specific range persistence.

## 1.4.3

- The preview and Reset now follow Meitou's fixPunchReach setting. For example, Hook shows 2 with the fix enabled and -2 with it disabled.
- Saved negative martial arts overrides follow the same rule for players and NPCs. Switching the setting does not rewrite the saved value. An open range trial is canceled when the setting changes.
- Ordinary weapon offsets and special values such as -999 retain their signs. The editor stops at zero for unarmed attacks while the fix is on.



## 1.4.2

- Published package name changed from Meitou Combat Styles to Meitou Combat Editor. Retained the internal ID and settings format.
- Opponents hold weapon-specific guards from the installed vanilla skeletons. The preview can choose a matching equipped sidearm or back weapon.

## 1.4.1

- Removed the upper client version bound. Checked loader compatibility on Meitou 0.43.1.

## 1.4.0

- Added an equipped opponent and global range overrides for all fighters using a technique.

## 1.3.0

- Added opponent spacing, live range trials, reset and persistence.

## 1.2 series

- Added portrait selection, equipped model previews, weight normalization, middle-button rotation and pressed button feedback.

## 1.1 and 1.0

- Added per-fighter exclusions, presets, source filters, animation playback and strict blocking of all excluded attacks.






