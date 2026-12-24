# Auto wag

When someone pets the top of a character's head, kisses them with Slappy, hugs them, grabs a breast, kisses a breast, or touches the penis or vagina, that character's tail wags. Petting your own head works the same way. The person who starts a kiss wags too. One hand on a breast is enough. Hugging does not count as a breast touch. Hugging face to face does not count as a kiss unless the lips meet.

With Slappy, hold **Alt** and left-click or right-click the top of a head to put a hand there. That can be another player's head, or your own. `/slappy hug` puts both arms around a nearby target.

Each reaction can be set to **Omit**, **Slow**, **Normal**, or **Hyped**:

- Tail wag when kissing
- Tail wag when hand resting on head
- Tail wag when hand petting head
- Tail wag when hugging
- Tail wag when breasts are grabbed or kissed
- Tail wag when touched below

Each Slow, Normal, and Hyped style has a tail height slider and a tail curl slider. Higher height raises the tail. Higher curl bends the tail up like a happy dog. Switching from one reaction to another eases into the new wag.

The same touches can also apply a facial expression to your character. Open `/autotailwag`, go to **Expressions**, and pick a face for kissing, a resting hand, petting, hugging, breasts, or a touch below. The expression stays on while that touch lasts, then your previous face returns.

Idle poses such as crossed arms or `/doze` do not start a wag. Touching yourself starts a wag while you use Slappy, such as holding Alt and clicking, or Ctrl and clicking. Someone else petting, kissing, hugging, or touching you still starts a wag.

When a Slappy leash is on you, **[Feri] Craaawl** turns on and you are put on the default idle pose, because that is the pose the crawl idle uses. The leash can be on the throat, a dragged skin spot, the plug, or another clip point. Crawl starts only when a Leash Holder and a different Leashed player are both marked. Carrying a free leash in both hands does not start crawl. The holder never crawls. The leashed player keeps crawling until the clip has been off their body for more than 5 seconds. A Slappy touch from the holder does not change those roles. `/autotailwag` shows the current holder, leashed player, carry state, and your role. When the leash comes off, the crawl mod turns back off and your previous pose returns. This needs Penumbra and **[Feri] Craaawl** installed. Uncheck **Enable auto crawl while leashed** on the General or Leash tab to disable it.

`/autotailwag` has four tabs: **General**, **Auto wag**, **Leash**, and **Expressions**.

To use a friend's wag settings, copy their share link from `/autotailwag`, target their character, paste the link, and apply it. That stores a snapshot. If they change their settings later, they need to send a new link.

Penumbra can turn this on and choose those reaction styles. Penumbra cannot see Slappy's hands, kisses, or hugs by itself, so the Auto Tail Wag plugin does that watching and moves the tail bones.

## Install for a friend

1. In game, open `/xlsettings`, then **Experimental**.
2. Under **Custom Plugin Repositories**, paste this link, click **+**, then save:

   `https://raw.githubusercontent.com/Sleepynado/Auto-wag/main/pluginmaster.json`

3. Open `/xlplugins`, find **Auto Tail Wag**, and install it.
4. Download the Penumbra mod:

   `https://github.com/Sleepynado/Auto-wag/raw/main/Auto%20tail%20wag.pmp`

5. In Penumbra, use **Import Mod**, select that `.pmp`, and enable **Auto tail wag**. If an older copy is already imported, import this one again.
6. Keep **Slappy & Grabby** loaded. To see each other's pets, kisses, hugs, and wags, both people need Slappy sync connected.
7. Open `/autotailwag`. The status lines should say the Penumbra mod is enabled and whether a pet, kiss, or hug is happening.

Penumbra is not what moves the tail. The plugin does that. With the default setting, the plugin waits until the **Auto tail wag** Penumbra mod is enabled. If Penumbra is not installed, open `/autotailwag` and turn off **Only wag while the Auto tail wag Penumbra mod is enabled**.

## Local install

1. In Penumbra, use **Import Mod** and select either:
   - the folder `Auto tail wag\Auto tail wag`
   - or `Auto tail wag.pmp`
2. Enable **Auto tail wag**. If you already imported an older copy, import this one again so the new options show up.
3. Build the plugin from this folder with `.\build.ps1`.
4. In game, open `/xlsettings`, then **Experimental**, and add this folder under Dev Plugin Locations:

   `Auto tail wag\plugin\bin\Release`

   The folder must contain `AutoTailWag.dll`, `AutoTailWag.json`, `Penumbra.Api.dll`, and `Luna.dll`.
5. Open `/xlplugins` and enable **Auto Tail Wag**. After a rebuild, disable and enable the plugin, or restart the game.
6. Open `/autotailwag`. The status lines should say the Penumbra mod is enabled and whether a pet, kiss, or hug is happening.
7. Keep Slappy & Grabby loaded.

`/autotailwag` opens the plugin settings.

## Penumbra options

- **Tail wag when kissing**: Omit, Slow, Normal, or Hyped. Used when this character kisses or is kissed.
- **Tail wag when hand resting on head**: Omit, Slow, Normal, or Hyped.
- **Tail wag when hand petting head**: Omit, Slow, Normal, or Hyped.
- **Tail wag when hugging**: Omit, Slow, Normal, or Hyped. Used when this character is hugged.
- **Tail wag when breasts are grabbed**: Omit, Slow, Normal, or Hyped. One hand is enough.
- **Tail wag when touched below**: Omit, Slow, Normal, or Hyped. Used when a hand touches the penis or vagina.

The plugin settings have the same choices, plus the wag speeds, widths, and tail heights.

## Notes

- The tail needs the usual tail bones, such as `n_sippo_a` through `n_sippo_e`. Vanilla Miqo'te tails and most custom tails that use those bones will wag.
- Your `/autotailwag` settings apply to your character.
- Other players' tails wag on your screen only if you add them to the selected players list. Apply their share link to use their settings.
- After changing sliders or reactions, press **Apply settings**.
- Other players see the wag on their own screen only if they also have this plugin, and Slappy sync so the pet, kiss, or hug shows on their screen.
- If Penumbra is missing, turn off **Only wag while the Auto tail wag Penumbra mod is enabled** in `/autotailwag`.
