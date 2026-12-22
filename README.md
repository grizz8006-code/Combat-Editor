# Meitou Combat Editor v1.7.0

Choose melee techniques, tune their reach and adjust their relative frequency for your squad or world NPCs.

## Install or update

Use Meitou Client 0.44.0 or later with code mods enabled. Close the client and back up styles.json beside the old DLL. Download the full ZIP from Releases. Extract Meitou Combat Editor directly into Kenshi/mods. Restore styles.json if needed. Disable older Combat Styles copies. Load the editor after animation mods and compatibility patches. Keep styles.json out of public uploads.

## Choose a fighter

Select a squad portrait and press Alt + F7. Filter by weapon or source. Bulk actions cover all filtered pages. Presets copy attack exclusions. Blocking all eligible moves can prevent melee attacks. Reset Fighter clears that fighter’s exclusions, range, chance and skill edits.

Edit NPCs searches loaded records. World rules exclude player squad members. A record rule covers every matching spawn across saves. Individual records take priority over squad, faction and global values. A block in any matching group wins. Imports may change player IDs.

## Preview and save

Middle-drag to orbit and scroll to zoom. Opponent adds a sparring partner. Animal attackers face a generic playable-race humanoid. Equipment, poses and spacing are approximate.

Edit Range adjusts the base offset in steps of 0.5. Effective reach adds half the weapon length. Estimated spacing includes body footprints at standard scale. Explicit negative martial arts edits shorten reach. Reset follows fixPunchReach for original attacks.

Edit Chance adjusts a relative weight from 0.1x to 10x. With two otherwise equal moves, 2x versus 1x gives about 67% versus 33% within their group. A lone eligible move keeps its original frequency. Use Block to disable a move. The report needs a matching combat check with the preview open. It reuses those conditions while editing. Hover for the full report. Other ranges can still compete for the final attack.

Save for All sets a global value across saves. Save for Pawn or Save for Target takes priority. Default stages the original value. Reset Pawn or Reset Target immediately removes that override and inherits the next applicable value. Reset Global immediately removes the shared override for that move. Cancel discards an unsaved trial.

## Meitou settings

Open Meitou’s mod settings for Combat Editor. Live trials are on by default and can affect matching combatants before saving. Disable them to experiment in the preview alone. You can also toggle custom ranges, custom weights, the chance report and opponent visibility on open. Restore defaults resets these six switches. Recenter moves the window. Both preserve combat edits and presets.

## Skill requirements

Open an attack preview and choose Edit Skill. Adjust Min and Max with the minus and plus buttons. Step cycles between 1, 5 and 10. Remove Skill Cap sets the maximum to 999. Default stages the original limits. Save for Pawn, Save for Target or Save for All commits the pair. Reset removes the selected override immediately. Reset Fighter also clears personal skill overrides.

Skill OK means the displayed skill passes that check. The list uses available character stats or a matching recent combat check. Unchecked means the skill is unknown. Select a weapon category for mixed techniques. For a world group, the last observed member may differ from the next one. The category warning spans all pages and sources. Blocks still win. Range, equipment and limb checks still apply.

For example, if Elbow Punch stops working above skill 20, select Remove Skill Cap and Save for Pawn. Existing minimum requirements stay in place. Live trials may affect combat before saving. Disable Apply custom skill requirements in Meitou settings to suspend saved limits.
