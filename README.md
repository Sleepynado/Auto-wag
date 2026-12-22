# Auto wag

When someone pets the top of a character's head, or kisses them with Slappy, that character's tail wags. Petting your own head works the same way.

With Slappy, hold **Alt** and left-click or right-click the top of a head to put a hand there. That can be another player's head, or your own. While the hand stays still, the tail wags slowly. While the hand moves, the tail wags faster.

Any Slappy kiss starts a wag as well, whether it lands on the lips or somewhere else. A kiss on the lips uses the fast wag. A kiss anywhere else uses the slow wag.

Penumbra can turn this on and choose how wide the slow and fast wags look. Penumbra cannot see Slappy's hands or kisses by itself, so the Auto Tail Wag plugin does that watching and moves the tail bones.

## Install for a friend

1. In game, open `/xlsettings`, then **Experimental**.
2. Under **Custom Plugin Repositories**, paste this link, click **+**, then save:

   `https://raw.githubusercontent.com/Sleepynado/Auto-wag/main/pluginmaster.json`

3. Open `/xlplugins`, find **Auto Tail Wag**, and install it.
4. Download the Penumbra mod:

   `https://github.com/Sleepynado/Auto-wag/raw/main/Auto%20tail%20wag.pmp`

5. In Penumbra, use **Import Mod**, select that `.pmp`, and enable **Auto tail wag**.
6. Keep **Slappy & Grabby** loaded. To see each other's pets, kisses, and wags, both people need Slappy sync connected.
7. Open `/autotailwag`. The status lines should say the Penumbra mod is enabled and whether a pet or kiss is happening.

Penumbra is not what moves the tail. The plugin does that. With the default setting, the plugin waits until the **Auto tail wag** Penumbra mod is enabled. If Penumbra is not installed, open `/autotailwag` and turn off **Only wag while the Auto tail wag Penumbra mod is enabled**.

## Local install

1. In Penumbra, use **Import Mod** and select either:
   - the folder `Auto tail wag\Auto tail wag`
   - or `Auto tail wag.pmp`
2. Enable **Auto tail wag**. If you already imported an older copy, import this one again so the new description and options show up.
3. Build the plugin from this folder with `.\build.ps1`.
4. In game, open `/xlsettings`, then **Experimental**, and add this folder under Dev Plugin Locations:

   `Auto tail wag\plugin\bin\Release`

   The folder must contain `AutoTailWag.dll`, `AutoTailWag.json`, `Penumbra.Api.dll`, and `Luna.dll`.
5. Open `/xlplugins` and enable **Auto Tail Wag**. After a rebuild, disable and enable the plugin, or restart the game.
6. Open `/autotailwag`. The status lines should say the Penumbra mod is enabled and whether a pet or kiss is happening.
7. Keep Slappy & Grabby loaded.

`/autotailwag` opens the plugin settings.

## Penumbra options

- **Head pets and kisses**: On or Off for that collection.
- **Slow wag**: Gentle, Nice and slow, or Wide. Used while a hand rests on the head, and while a kiss lands somewhere other than the lips.
- **Fast wag**: Lively, Intense, or Very intense. Used while the hand moves, or while the lips are kissed.

The plugin settings can also change the two wag speeds and sizes.

## Notes

- The tail needs the usual tail bones, such as `n_sippo_a` through `n_sippo_e`. Vanilla Miqo'te tails and most custom tails that use those bones will wag.
- Other players see the wag on their own screen only if they also have this plugin, and Slappy sync so the pet or kiss shows on their screen.
- If Penumbra is missing, turn off **Only wag while the Auto tail wag Penumbra mod is enabled** in `/autotailwag`.
