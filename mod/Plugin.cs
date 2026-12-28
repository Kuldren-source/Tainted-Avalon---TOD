using System;
using System.IO;
using System.Runtime.InteropServices;
using Awaken.TG.Main.Heroes;
using Awaken.TG.Main.Heroes.CharacterSheet;
using Awaken.TG.Main.Heroes.Statuses.Duration;
using Awaken.TG.Main.Maps.Compasses;
using Awaken.TG.Main.Stories;
using Awaken.TG.Main.Stories.Quests;
using Awaken.TG.Main.Timing;
using Awaken.TG.Main.UI.HUD;
using Awaken.TG.MVC;
using Awaken.TG.MVC.UI.Handlers.States;
using Awaken.Utility.Times;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AvalonClock;

public enum DialPosition { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight, Custom }
public enum HudMode { AlwaysOn, ExplorationOnly, WithCompass, OnKeybind }

[BepInPlugin("avalonclock", "Avalon Clock", "1.0.1")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource L;
    internal static ConfigFile Cfg;
    internal static ConfigEntry<bool> Visible, ShowTime, Use24h, Glow;
    internal static ConfigEntry<HudMode> Mode;
    internal static ConfigEntry<DialPosition> Position;
    internal static ConfigEntry<float> OffsetX, OffsetY, CenterTopOffset, CustomX, CustomY, Scale, Opacity, KeySeconds, WarnHours;
    internal static ConfigEntry<int> Key;

    public override void Load()
    {
        L = Log; Cfg = Config;
        Visible = Config.Bind("Display", "Visible", true, "Show the dial.");
        ShowTime = Config.Bind("Display", "ShowTime", true, "Show the time in numbers under the dial.");
        Use24h = Config.Bind("Display", "Use24HourTime", true, "true = 14:35, false = 2:35 PM");
        Mode = Config.Bind("Display", "Mode", HudMode.AlwaysOn, "AlwaysOn | ExplorationOnly = hides in combat and dialogue | WithCompass = only while the compass is showing | OnKeybind = appears briefly when you press the key.");
        KeySeconds = Config.Bind("Display", "KeybindSeconds", 6f, "How long the dial stays up in OnKeybind mode.");
        Glow = Config.Bind("Wyrdness", "Glow", true, "Crimson-violet glow on the horizon line as Wyrdnight approaches and while it lasts.");
        WarnHours = Config.Bind("Wyrdness", "WarningHours", 1.5f, new ConfigDescription("In-game hours before nightfall that the glow starts building.", new AcceptableValueRange<float>(0f, 6f)));
        Position = Config.Bind("Layout", "Position", DialPosition.TopRight, "Where the dial sits on screen.");
        OffsetX = Config.Bind("Layout", "OffsetX", 24f, "Distance from the left/right edge (1080p pixels).");
        OffsetY = Config.Bind("Layout", "OffsetY", 20f, "Distance from the top/bottom edge (1080p pixels).");
        CenterTopOffset = Config.Bind("Layout", "TopCenterOffsetY", 90f, "Distance from the top edge in the TopCenter position, to clear the compass.");
        CustomX = Config.Bind("Layout", "CustomX", 0.5f, "Custom position: centre of the dial, 0 = left, 1 = right. Set by dragging.");
        CustomY = Config.Bind("Layout", "CustomY", 0.8f, "Custom position: centre of the dial, 0 = bottom, 1 = top. Set by dragging.");
        Scale = Config.Bind("Layout", "Scale", 0.42f, new ConfigDescription("Size of the dial.", new AcceptableValueRange<float>(0.15f, 1.5f)));
        Opacity = Config.Bind("Layout", "Opacity", 0.92f, new ConfigDescription("Overall opacity.", new AcceptableValueRange<float>(0.1f, 1f)));
        Key = Config.Bind("Keys", "KeyCode", 0x76, "Windows virtual-key code, 118 = F7. Key: show/hide. Shift+Key: next HUD mode. Ctrl+Key: edit mode (drag with the mouse when a cursor is visible, or arrow keys; PageUp/PageDown = size; Home = next preset).");
        Config.SaveOnConfigSet = false; Config.Save();
        AddComponent<ClockBehaviour>();
        L.LogInfo("Avalon Clock loaded");
    }
}

public class ClockBehaviour : MonoBehaviour
{
    // Geometry of art/dial.png (see art/make_art.py)
    const float W = 640, H = 400, CX = 320, CY = 285, R = 235, IconSize = 150;

    public ClockBehaviour(IntPtr p) : base(p) { }

    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr w, ref PT p);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w, out RC r);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    GameObject _root; RectTransform _dial, _sunRt, _moonRt; Canvas _canvas; CanvasGroup _group; RawImage _sun, _moon, _wyrd; TextMeshProUGUI _text;
    GameRealTime _time; VHeroHUD _hud;
    float _nextLookup, _nextConfig, _alpha; int _lastMinute = -1; DateTime _cfgStamp;
    bool _keyDown, _homeDown, _edit, _drag, _dialogue, _loggedTime, _loggedLayout; float _showUntil, _noticeUntil, _glow; Vector2 _grab; VMapCompass _compass; int _errors;
    Vector2 _base; float _shift, _shiftTarget, _nextAvoid, _holdUntil, _logAt; VQuestTracker _quests; bool _loggedPoints;
    Il2CppArrayBase<VCCharacterPointsAvailable> _points;

    void Update()
    {
        if (_errors >= 5) return;
        try { Tick(); }
        catch (Exception e)
        {
            Plugin.L.LogError(e);
            if (++_errors >= 5) { Plugin.L.LogError("Too many errors, dial disabled for this session."); if (_root != null) _root.SetActive(false); }
        }
    }

    void Tick()
    {
        var now = Time.unscaledTime;
        if (now >= _nextLookup)
        {
            _nextLookup = now + 1f;
            _time = World.Services == null ? null : World.Any<GameRealTime>();
            if (_hud == null) { _hud = UnityEngine.Object.FindAnyObjectByType<VHeroHUD>(); _loggedLayout = false; }
            if (_compass == null) _compass = UnityEngine.Object.FindAnyObjectByType<VMapCompass>();
            if (_quests == null) _quests = UnityEngine.Object.FindAnyObjectByType<VQuestTracker>();
            _points = UnityEngine.Object.FindObjectsByType<VCCharacterPointsAvailable>(FindObjectsSortMode.None);
            _dialogue = UnityEngine.Object.FindAnyObjectByType<VDialogue>() != null;
        }
        if (now >= _nextConfig) { _nextConfig = now + 2f; ReloadConfigIfChanged(); }
        if (_time == null || _hud == null) { if (_root != null) _group.alpha = _alpha = 0; return; }

        if (_root == null) Build();
        if (_text == null) BuildText();
        Keys();

        var target = _edit ? 1f : HudShown() && (now < _noticeUntil || ModeShows(now)) ? Plugin.Opacity.Value : 0f;
        if (_edit) Edit();
        _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime * 3f);
        _group.alpha = _alpha;
        if (_alpha <= 0f) return;
        if (_logAt == 0f) _logAt = now + 2f;
        if (!_loggedLayout && now > _logAt) LogLayout();
        Avoid(now);
        Draw(_time.WeatherTime);
    }

    bool HudShown()
    {
        if (!_hud.gameObject.activeInHierarchy) return false;
        var stack = UIStateStack.Instance;
        var state = stack == null ? null : stack.State;
        return state == null || (state.HudState & HUDState.CompassHidden) == 0;
    }

    bool ModeShows(float now)
    {
        if (Plugin.Mode.Value == HudMode.OnKeybind) return now < _showUntil;
        if (!Plugin.Visible.Value) return false;
        switch (Plugin.Mode.Value)
        {
            case HudMode.ExplorationOnly: return !_dialogue && !UntilHeroEndOfCombat.IsInCombat;
            case HudMode.WithCompass: return _compass != null && _compass.gameObject.activeInHierarchy && _compass.content.alpha > 0.05f;
            default: return true;
        }
    }

    // Builds before nightfall, burns through the night, brighter and pulsing while the hero is exposed to the Wyrdness.
    void DrawGlow(bool day, float hoursToDusk, float nightLeft)
    {
        float target = 0f;
        if (Plugin.Glow.Value)
        {
            if (day) { float w = Plugin.WarnHours.Value; if (w > 0f && hoursToDusk < w) target = 0.6f * (1f - hoursToDusk / w); }
            else
            {
                var hero = Hero.Current; var wn = hero == null ? null : hero.HeroWyrdNight;
                bool exposed = wn != null && wn.IsHeroInWyrdness;
                target = (exposed ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 1.8f) : 0.5f) * Mathf.Clamp01(nightLeft / 0.5f);
            }
        }
        _glow = Mathf.MoveTowards(_glow, target, Time.unscaledDeltaTime * 0.6f);
        _wyrd.color = new Color(1f, 1f, 1f, _glow);
    }

    void Draw(ARDateTime t)
    {
        int hour = t.Hour, minute = t.Minutes;
        float h = (float)(t.TotalSeconds % 86400.0 / 3600.0);
        // TotalSeconds may be measured from an arbitrary epoch: trust Hour/Minutes if they disagree.
        if (Mathf.Abs(h - (hour + minute / 60f)) > 0.05f) h = hour + minute / 60f;
        float dawn = (float)ARDateTime.NightEndTime.TotalHours, dusk = (float)ARDateTime.NightStartTime.TotalHours;
        if (!_loggedTime) { _loggedTime = true; Plugin.L.LogInfo($"Game time {hour:00}:{minute:00}, day runs {dawn:0.00}h to {dusk:0.00}h"); }
        float dayLen = Mathf.Repeat(dusk - dawn, 24f);
        if (dayLen < 1f || dayLen > 23f) { dawn = 6f; dayLen = 14f; }
        float since = Mathf.Repeat(h - dawn, 24f);
        bool day = since < dayLen;
        float p = day ? since / dayLen : (since - dayLen) / (24f - dayLen);
        float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(p, 1f - p) / 0.05f);
        Place(_sunRt, _sun, p, day ? edge : 0f);
        Place(_moonRt, _moon, p, day ? 0f : edge);

        DrawGlow(day, dayLen - since, 24f - since);

        if (_text == null || Time.unscaledTime < _noticeUntil) return;
        bool show = Plugin.ShowTime.Value;
        if (_text.gameObject.activeSelf != show) _text.gameObject.SetActive(show);
        int key = hour * 60 + minute + (Plugin.Use24h.Value ? 0 : 10000);
        if (!show || key == _lastMinute) return;
        _lastMinute = key;
        _text.text = Plugin.Use24h.Value ? $"{hour:00}:{minute:00}" : $"{(hour + 11) % 12 + 1}:{minute:00} {(hour < 12 ? "AM" : "PM")}";
    }

    static void Place(RectTransform rt, RawImage img, float p, float alpha)
    {
        float a = Mathf.PI * (1f - p);
        rt.anchoredPosition = new Vector2(CX + R * Mathf.Cos(a), -(CY - R * Mathf.Sin(a)));
        img.color = new Color(1f, 1f, 1f, alpha);
    }

    void Build()
    {
        _root = new GameObject("AvalonClock") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(_root);
        var canvas = _canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 0;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
        _group = _root.AddComponent<CanvasGroup>(); _group.alpha = 0; _group.interactable = false; _group.blocksRaycasts = false;
        _root.AddComponent<GraphicRaycaster>();
        _dial = Img("dial", _root.transform, W, H).rectTransform;
        _wyrd = Img("wyrd", _dial, W, H); Origin(_wyrd.rectTransform); _wyrd.rectTransform.anchoredPosition = new Vector2(W / 2, -H / 2); _wyrd.color = new Color(1, 1, 1, 0);
        _sun = Img("sun", _dial, IconSize, IconSize); _sunRt = _sun.rectTransform; Origin(_sunRt);
        _moon = Img("moon", _dial, IconSize, IconSize); _moonRt = _moon.rectTransform; Origin(_moonRt);
        Layout();
        Plugin.L.LogInfo("Dial created");
    }

    static void Origin(RectTransform rt) { rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(.5f, .5f); }

    static RawImage Img(string name, Transform parent, float w, float h)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<RawImage>(); img.texture = Tex(name + ".png"); img.raycastTarget = false;
        img.rectTransform.sizeDelta = new Vector2(w, h);
        return img;
    }

    static Texture2D Tex(string res)
    {
        using var s = typeof(Plugin).Assembly.GetManifestResourceStream(res);
        using var m = new MemoryStream(); s.CopyTo(m);
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
        if (!ImageConversion.LoadImage(t, new Il2CppStructArray<byte>(m.ToArray()), false)) throw new Exception("Could not load " + res);
        t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
        return t;
    }

    void BuildText()
    {
        var src = _hud._arrows; var font = src != null ? src.font : null;   // the HUD's own lettering
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null) return;
        var go = new GameObject("time") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.SetParent(_dial, false);
        _text = go.AddComponent<TextMeshProUGUI>();
        _text.font = font; _text.fontSize = 46; _text.characterSpacing = 6; _text.alignment = TextAlignmentOptions.Center;
        _text.color = new Color(.85f, .78f, .61f, 1f); _text.raycastTarget = false; _text.enableWordWrapping = false;
        var rt = _text.rectTransform; Origin(rt); rt.sizeDelta = new Vector2(W, 60); rt.anchoredPosition = new Vector2(CX, -332);
        _lastMinute = -1;
        Plugin.L.LogInfo("Time text uses font " + font.name);
    }

    void Layout()
    {
        if (_dial == null) return;
        var p = Plugin.Position.Value;
        var s = Plugin.Scale.Value; _dial.localScale = new Vector3(s, s, 1);
        if (p == DialPosition.Custom)
        {
            _dial.anchorMin = _dial.anchorMax = new Vector2(Mathf.Clamp01(Plugin.CustomX.Value), Mathf.Clamp01(Plugin.CustomY.Value));
            _dial.pivot = new Vector2(.5f, .5f); _dial.anchoredPosition = _base = Vector2.zero; _shift = _shiftTarget = 0f; return;
        }
        bool top = p <= DialPosition.TopRight; int col = (int)p % 3;
        var a = new Vector2(col * .5f, top ? 1 : 0);
        _dial.anchorMin = _dial.anchorMax = _dial.pivot = a;
        _base = new Vector2(col == 2 ? -Plugin.OffsetX.Value : col == 1 ? 0 : Plugin.OffsetX.Value, top ? -(col == 1 ? Plugin.CenterTopOffset.Value : Plugin.OffsetY.Value) : Plugin.OffsetY.Value);
        _nextAvoid = 0f; _dial.anchoredPosition = _base + new Vector2(0, _shift);
    }

    void ReloadConfigIfChanged()
    {
        var stamp = File.GetLastWriteTimeUtc(Plugin.Cfg.ConfigFilePath);
        if (stamp == _cfgStamp || _edit) return;
        bool first = _cfgStamp == default; _cfgStamp = stamp;
        if (first) return;
        Plugin.Cfg.Reload(); _lastMinute = -1; Layout();
    }

    void Keys()
    {
        if (!Application.isFocused) { _drag = false; return; }
        if (!Pressed(Plugin.Key.Value, ref _keyDown)) return;
        if (Down(0x11)) SetEdit(!_edit);
        else if (Down(0x10)) { Plugin.Mode.Value = (HudMode)(((int)Plugin.Mode.Value + 1) % 4); Notice(ModeName()); Save(); }
        else if (Plugin.Mode.Value == HudMode.OnKeybind) _showUntil = Time.unscaledTime < _showUntil ? 0f : Time.unscaledTime + Plugin.KeySeconds.Value;
        else { Plugin.Visible.Value = !Plugin.Visible.Value; _noticeUntil = 0f; Save(); }
    }

    static string ModeName() => Plugin.Mode.Value switch
    { HudMode.ExplorationOnly => "Exploration only", HudMode.WithCompass => "With compass", HudMode.OnKeybind => "On key press", _ => "Always on" };

    void Notice(string msg)
    {
        _noticeUntil = Time.unscaledTime + 2f; _lastMinute = -1;
        if (_text != null) { _text.gameObject.SetActive(true); _text.text = msg; }
    }

    void SetEdit(bool on)
    {
        _edit = on; _drag = false; _canvas.sortingOrder = on ? 30000 : 0;   // above menus while editing, so it can be grabbed there
        _group.blocksRaycasts = on; _dial.GetComponent<RawImage>().raycastTarget = on;
        if (!on) Save();
        Notice(on ? "Move the dial" : "Saved");
    }

    void Edit()
    {
        if (!Application.isFocused) return;
        float dt = Time.unscaledDeltaTime, step = (Down(0x10) ? 0.3f : 0.08f) * dt;
        var d = new Vector2((Down(0x27) ? 1 : 0) - (Down(0x25) ? 1 : 0), (Down(0x26) ? 1 : 0) - (Down(0x28) ? 1 : 0));
        if (d != Vector2.zero) MoveTo(Center() + d * step);
        float z = (Down(0x21) ? 1 : 0) - (Down(0x22) ? 1 : 0);
        if (z != 0) { Plugin.Scale.Value = Mathf.Clamp(Plugin.Scale.Value * (1f + z * 0.6f * dt), 0.15f, 1.5f); Layout(); }
        if (Pressed(0x24, ref _homeDown)) { Plugin.Position.Value = (DialPosition)(((int)Plugin.Position.Value + 1) % 6); Layout(); }

        if (!Down(0x01) || Cursor.lockState == CursorLockMode.Locked || !Mouse(out var m)) { _drag = false; return; }
        var c = Center();
        if (!_drag)
        {
            var half = new Vector2(W, H) * (_dial.lossyScale.x * 0.5f);
            if (Mathf.Abs((m.x - c.x) * Screen.width) > half.x || Mathf.Abs((m.y - c.y) * Screen.height) > half.y) return;
            _drag = true; _grab = c - m;
        }
        MoveTo(m + _grab);
    }

    Vector2 Center()
    {
        var p = _dial.TransformPoint(new Vector3(_dial.rect.center.x, _dial.rect.center.y, 0));
        return new Vector2(p.x / Screen.width, p.y / Screen.height);
    }

    void MoveTo(Vector2 c)
    {
        Plugin.CustomX.Value = Mathf.Clamp01(c.x); Plugin.CustomY.Value = Mathf.Clamp01(c.y);
        Plugin.Position.Value = DialPosition.Custom; Layout();
    }

    // Mouse position as a 0..1 fraction of the game window, origin bottom left.
    static bool Mouse(out Vector2 m)
    {
        m = default; var w = GetForegroundWindow();
        if (!GetCursorPos(out var p) || !ScreenToClient(w, ref p) || !GetClientRect(w, out var r) || r.R <= 0 || r.B <= 0) return false;
        m = new Vector2(p.X / (float)r.R, 1f - p.Y / (float)r.B); return true;
    }

    void Save() { Plugin.Cfg.Save(); _cfgStamp = File.GetLastWriteTimeUtc(Plugin.Cfg.ConfigFilePath); }

    static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    static bool Pressed(int vk, ref bool was)
    {
        bool d = vk > 0 && (GetAsyncKeyState(vk) & 0x8000) != 0, hit = d && !was; was = d; return hit;
    }

    // Records where the game's own HUD pieces are, to choose a spot that does not overlap them.
    // Slides the dial clear of HUD text that comes and goes in the same corner (unspent points, quests, enemy bars).
    // A custom position is left exactly where the player put it.
    void Avoid(float now)
    {
        var pos = Plugin.Position.Value;
        if (_edit || pos == DialPosition.Custom) { if (_shift != 0f) { _shift = _shiftTarget = 0f; _dial.anchoredPosition = _base; } return; }
        bool top = pos <= DialPosition.TopRight; float k = _canvas.scaleFactor;
        if (now >= _nextAvoid && k > 0f)
        {
            _nextAvoid = now + 0.25f;
            var c = new Il2CppStructArray<Vector3>(4); _dial.GetWorldCorners(c);
            float off = _shift * k, need = 0f;
            var dial = Rect.MinMaxRect(c[0].x, c[0].y - off, c[2].x, c[2].y - off);
            if (_points != null) foreach (var p in _points)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                need = Clear(p.pointsText, dial, top, k, need, true); need = Clear(p.memoriesText, dial, top, k, need, true); need = Clear(p.goToBonfireText, dial, top, k, need, true);
            }
            if (_quests != null && _quests.gameObject.activeInHierarchy) foreach (var t in _quests.GetComponentsInChildren<TextMeshProUGUI>(false)) need = Clear(t, dial, top, k, need, false);
            if (_hud.centerBars != null) foreach (var g in _hud.centerBars.GetComponentsInChildren<Graphic>(false)) need = Clear(g, dial, top, k, need, false);
            if (need > 0f) { _holdUntil = now + 1.5f; _shiftTarget = (top ? -1f : 1f) * need / k; }
            else if (now > _holdUntil) _shiftTarget = 0f;
        }
        if (_shift == _shiftTarget) return;
        _shift = Mathf.MoveTowards(_shift, _shiftTarget, Time.unscaledDeltaTime * 400f);
        _dial.anchoredPosition = _base + new Vector2(0, _shift);
    }

    // How far (pixels) the dial must move to clear this element, or `need` if that is already further.
    float Clear(Graphic g, Rect dial, bool top, float k, float need, bool points)
    {
        if (g == null || !g.isActiveAndEnabled || g.color.a * g.canvasRenderer.GetInheritedAlpha() < 0.05f) return need;
        var rt = g.rectTransform; Vector3 lo, hi; var tmp = g.TryCast<TextMeshProUGUI>();
        if (tmp != null)
        {
            if (string.IsNullOrWhiteSpace(tmp.text)) return need;
            var b = tmp.textBounds; lo = rt.TransformPoint(b.min); hi = rt.TransformPoint(b.max);
        }
        else { lo = rt.TransformPoint(new Vector3(rt.rect.xMin, rt.rect.yMin, 0)); hi = rt.TransformPoint(new Vector3(rt.rect.xMax, rt.rect.yMax, 0)); }
        if (points && !_loggedPoints && hi.x > lo.x) { _loggedPoints = true; Plugin.L.LogInfo($"Points notice at ({lo.x:0},{lo.y:0}) to ({hi.x:0},{hi.y:0}), dial ({dial.xMin:0},{dial.yMin:0}) to ({dial.xMax:0},{dial.yMax:0})"); }
        if (hi.x - lo.x > Screen.width * 0.6f || hi.x <= lo.x || hi.y <= lo.y) return need;   // full-screen or empty
        if (hi.x < dial.xMin || lo.x > dial.xMax) return need;
        // compare with where the dial would already be after `need`
        float a = dial.yMin - (top ? need : -need), z = dial.yMax - (top ? need : -need);
        if (hi.y < a || lo.y > z) return need;
        return Mathf.Clamp(top ? dial.yMax - lo.y + 8f * k : hi.y - dial.yMin + 8f * k, need, Screen.height * 0.5f);
    }

    void LogLayout()
    {
        _loggedLayout = true;
        Plugin.L.LogInfo($"Screen {Screen.width}x{Screen.height}");
        LogRect("hero bars", _hud.heroBarsTransform); LogRect("centre bars", _hud.centerBars);
        var c = UnityEngine.Object.FindAnyObjectByType<VMapCompass>(); LogRect("compass", c == null ? null : c.transform);
        var q = UnityEngine.Object.FindAnyObjectByType<VQuestTracker>(); LogRect("quest tracker", q == null ? null : q.transform);
        LogRect("dial", _dial);
    }

    static void LogRect(string name, Transform t)
    {
        var rt = t == null ? null : t.TryCast<RectTransform>();
        if (rt == null) { Plugin.L.LogInfo($"  {name}: not found"); return; }
        var c = new Il2CppStructArray<Vector3>(4); rt.GetWorldCorners(c);
        Plugin.L.LogInfo($"  {name}: ({c[0].x:0},{c[0].y:0}) to ({c[2].x:0},{c[2].y:0})");
    }
}
