using System.Runtime.InteropServices;
using System.Text.Json;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AutoTailWag.Services;

internal sealed class SlappyInput
{
    private const int ComboCtrl = 0x100;
    private const int ComboShift = 0x200;
    private const int ComboAlt = 0x400;
    private const int ComboMods = ComboCtrl | ComboShift | ComboAlt;

    private readonly IKeyState keys;
    private readonly string configPath;
    private DateTime nextReload = DateTime.MinValue;
    private int grabKey = (int)VirtualKey.MENU;
    private int groupKey = (int)VirtualKey.CONTROL;
    private int leftHandKey = (int)VirtualKey.LBUTTON;
    private int rightHandKey = (int)VirtualKey.RBUTTON;
    private int kissKey;
    private int lipKissKey;
    private int hugKey;

    public SlappyInput(IKeyState keys, IDalamudPluginInterface pluginInterface)
    {
        this.keys = keys;
        var folder = pluginInterface.ConfigDirectory.Parent?.FullName
            ?? pluginInterface.ConfigDirectory.FullName;
        configPath = Path.Combine(folder, "GrabbySlappy.json");
        Reload();
    }

    public bool Grabbing
    {
        get
        {
            ReloadIfNeeded();
            var grab = ComboDown(grabKey) || ComboDown(groupKey);
            var hand = ComboDown(leftHandKey) || ComboDown(rightHandKey);
            return grab && hand;
        }
    }

    public bool Kissing
    {
        get
        {
            ReloadIfNeeded();
            return ComboDown(kissKey) || ComboDown(lipKissKey);
        }
    }

    public bool Hugging
    {
        get
        {
            ReloadIfNeeded();
            return ComboDown(hugKey);
        }
    }

    public bool SelfTouchAllowed => Grabbing;

    private void ReloadIfNeeded()
    {
        if (DateTime.UtcNow < nextReload)
            return;
        Reload();
    }

    private void Reload()
    {
        nextReload = DateTime.UtcNow.AddSeconds(3);
        try
        {
            if (!File.Exists(configPath))
                return;

            using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
            var root = doc.RootElement;
            grabKey = ReadInt(root, "Key", grabKey);
            groupKey = ReadInt(root, "GroupKey", groupKey);
            leftHandKey = ReadInt(root, "LeftHandKey", leftHandKey);
            rightHandKey = ReadInt(root, "RightHandKey", rightHandKey);
            kissKey = ReadInt(root, "KissKey", kissKey);
            lipKissKey = ReadInt(root, "LipKissKey", lipKissKey);
            hugKey = ReadInt(root, "HugKey", hugKey);
            if (leftHandKey == 0)
                leftHandKey = (int)VirtualKey.LBUTTON;
            if (rightHandKey == 0)
                rightHandKey = (int)VirtualKey.RBUTTON;
        }
        catch
        {
            // Keep the last readable Slappy keys, or the defaults.
        }
    }

    private static int ReadInt(JsonElement root, string name, int fallback)
        => root.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : fallback;

    private bool ComboDown(int combo)
    {
        if (combo == 0)
            return false;

        var key = (VirtualKey)(combo & 0xFF);
        var mods = combo & ComboMods;
        if (ModFlag(key) is var flag and not 0)
        {
            mods |= flag;
            key = 0;
        }

        if ((ModsDown() & mods) != mods)
            return false;
        return key == 0 ? mods != 0 : KeyDown(key);
    }

    private int ModsDown()
        => (KeyDown(VirtualKey.CONTROL) ? ComboCtrl : 0)
            | (KeyDown(VirtualKey.SHIFT) ? ComboShift : 0)
            | (KeyDown(VirtualKey.MENU) ? ComboAlt : 0);

    private static int ModFlag(VirtualKey key) => key switch
    {
        VirtualKey.CONTROL or VirtualKey.LCONTROL or VirtualKey.RCONTROL => ComboCtrl,
        VirtualKey.SHIFT or VirtualKey.LSHIFT or VirtualKey.RSHIFT => ComboShift,
        VirtualKey.MENU or VirtualKey.LMENU or VirtualKey.RMENU => ComboAlt,
        _ => 0,
    };

    private bool KeyDown(VirtualKey key)
    {
        if (key is VirtualKey.LBUTTON or VirtualKey.RBUTTON or VirtualKey.MBUTTON or VirtualKey.XBUTTON1 or VirtualKey.XBUTTON2)
            return (GetAsyncKeyState((int)key) & 0x8000) != 0;

        try
        {
            if (keys.IsVirtualKeyValid(key) && keys[key])
                return true;
        }
        catch
        {
            // Fall through to the Windows key state.
        }

        return (GetAsyncKeyState((int)key) & 0x8000) != 0;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
