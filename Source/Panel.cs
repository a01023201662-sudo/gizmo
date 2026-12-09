using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace YJ.ResourceGizmoPanel
{
    public sealed class PanelSettings : ModSettings
    {
        public bool enabled = true, collapsed = false, diagnostics = true, hideOriginal = true;
        public int columns = 2;
        public float gap = 5f, x = -1f, y = -1f;
        public override void ExposeData()
        {
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref collapsed, "collapsed", false);
            Scribe_Values.Look(ref diagnostics, "diagnosticsV012", true);
            Scribe_Values.Look(ref hideOriginal, "hideOriginal", true);
            Scribe_Values.Look(ref columns, "columns", 2);
            Scribe_Values.Look(ref gap, "gap", 5f);
            Scribe_Values.Look(ref x, "x", -1f);
            Scribe_Values.Look(ref y, "y", -1f);
        }
    }

    public sealed class PanelMod : Mod
    {
        internal static PanelSettings Settings;
        internal static PanelMod Instance;
        public PanelMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<PanelSettings>();
            Log.Message("[ResourceGizmoPanel] v0.1.3 DLL loaded; enabled=" + Settings.enabled);
        }
        public override string SettingsCategory() { return "자원 기즈모 패널"; }
        public override void DoSettingsWindowContents(Rect rect)
        {
            var s = Settings;
            float y = rect.y + 10f;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "자원 게이지 분리", ref s.enabled); y += 34;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "기본 접힘 상태", ref s.collapsed); y += 34;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "선택 림별 기즈모 진단 로그", ref s.diagnostics); y += 34;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "독립 패널 표시 성공 시 원본 숨김", ref s.hideOriginal); y += 40;
            Widgets.Label(new Rect(rect.x, y, rect.width, 26), "v0.1.3 / " + PanelPatch.Status); y += 30;
            Widgets.Label(new Rect(rect.x, y, rect.width, 26), "최대 열 수: " + s.columns); y += 26;
            s.columns = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(rect.x, y, rect.width, 22), s.columns, 1, 4, false, null, "1", "4", 1)); y += 34;
            Widgets.Label(new Rect(rect.x, y, rect.width, 26), "간격: " + s.gap.ToString("0")); y += 26;
            s.gap = Widgets.HorizontalSlider(new Rect(rect.x, y, rect.width, 22), s.gap, 2, 16, false, null, "2", "16", 1); y += 34;
            if (Widgets.ButtonText(new Rect(rect.x, y, 220, 30), "패널 위치 초기화")) { s.x = s.y = -1; s.collapsed = false; PanelPatch.ResetPage(); }
            y += 40;
            Widgets.Label(new Rect(rect.x, y, rect.width, 100), "패널 제목을 드래그하여 이동할 수 있습니다.\n원본 게이지의 크기와 조작을 보존합니다. 공간이 부족하면 페이지로 나눕니다.\n문제가 생기면 자원 게이지 분리를 끄면 기존 배치로 돌아갑니다.");
        }
    }

    // The independent map component is discovered by vanilla; no Harmony hook is
    // required to display the panel. Harmony is only used to suppress duplicates.
    public sealed class ResourcePanelMapComponent : MapComponent
    {
        private static bool announced;
        public ResourcePanelMapComponent(Map map) : base(map)
        {
            if (!announced) { announced = true; Log.Message("[ResourceGizmoPanel] v0.1.3 MapComponent created."); }
        }
        public override void MapComponentOnGUI()
        {
            if (Find.CurrentMap == map) PanelPatch.OnMapGUI();
        }
    }

    [StaticConstructorOnStartup]
    internal static class Bootstrap
    {
        static Bootstrap()
        {
            try
            {
                var method = AccessTools.Method(typeof(GizmoGridDrawer), "DrawGizmoGrid", new Type[] {
                    typeof(IEnumerable<Gizmo>), typeof(float), typeof(Gizmo).MakeByRefType(),
                    typeof(Func<Gizmo,bool>), typeof(Func<Gizmo,bool>), typeof(Func<Gizmo,bool>), typeof(bool) });
                var outer = AccessTools.Method(typeof(MapGizmoUtility), "MapUIOnGUI", Type.EmptyTypes);
                if (method == null || outer == null) { Log.Warning("[ResourceGizmoPanel] Optional duplicate-filter API unavailable. Independent panel still active."); return; }
                var h = new Harmony("yj.resourcegizmopanel");
                h.Patch(outer, prefix: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.EnterScope)),
                    finalizer: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.LeaveScope)));
                h.Patch(method, prefix: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.FilterGrid)) { priority = Priority.Last });
                Log.Message("[ResourceGizmoPanel] v0.1.3 optional duplicate filter installed.");
            }
            catch (Exception ex) { Log.Warning("[ResourceGizmoPanel] Duplicate filter unavailable; independent panel still active. " + ex); }
        }
    }

    internal static class PanelPatch
    {
        private const float NativeHeight = 75f, Header = 29f, Pad = 7f;
        private static readonly string[] TargetNames = {
            "RimMurim.Gizmo_NaegongBar", "RimMurim.Gizmo_CultivationBar",
            "ManaOdyssey.Hud.Gizmo_ManaBar", "ManaOdyssey.Hud.Gizmo_Souls",
            "RimWorld.GeneGizmo_ResourceHemogen", "RimWorld.PsychicEntropyGizmo"
        };
        private static readonly float[] NativeWidths = {160f, 160f, 212f, 140f, 160f, 212f};
        private static readonly string[] Labels = {"내공", "경지 수위", "마나", "영혼", "혈액정수", "사이킥"};
        private static readonly HashSet<string> BadClasses = new HashSet<string>();
        [ThreadStatic] private static int scopeDepth;
        public static void EnterScope() { scopeDepth++; }
        public static Exception LeaveScope(Exception __exception) { scopeDepth = Math.Max(0, scopeDepth - 1); return __exception; }
        private static bool dragging, announcedGui, announcedGrid;
        private static int captureFrame = -1, drawnFrame = -1;
        private static Pawn capturePawn, drawnPawn;
        private static List<Gizmo> captureList = new List<Gizmo>();
        private static HashSet<int> drawnKinds = new HashSet<int>();
        private static string captureNote = "", providerNote = "", lastDrawError;
        // Retain the real mana gizmo per actual CompManaCast (mouse drag and ghost animation state).
        private sealed class ManaCache { public Gizmo gizmo; }
        private static readonly ConditionalWeakTable<ThingComp, ManaCache> ManaBars = new ConditionalWeakTable<ThingComp, ManaCache>();
        // Independent native psychic widget, not the tracker.GetGizmo() cache (which
        // another mod may replace). Retain the instance for target-slider drag state.
        private sealed class PsychicCache { public Gizmo gizmo; }
        private static readonly ConditionalWeakTable<Pawn_PsychicEntropyTracker, PsychicCache> PsychicBars = new ConditionalWeakTable<Pawn_PsychicEntropyTracker, PsychicCache>();
        private static Gizmo forcedPsychic;
        private static bool PanelVisible(Gizmo g)
        {
            return g != null && (ReferenceEquals(g, forcedPsychic) || g.Visible);
        }
        private static string RawVisible(Gizmo g)
        {
            try { return g == null ? "null" : g.Visible.ToString(); }
            catch (Exception ex) { return "error:" + ex.GetType().Name; }
        }
        internal static string Status { get { return "GUI=" + announcedGui + " / Grid=" + announcedGrid; } }
        private static Vector2 dragOffset;
        private static int page, lastPawn = -1;
        private static string lastSignature;
        internal static void ResetPage() { page = 0; }

        internal sealed class DrawState { public Gizmo hover; }
        private sealed class Entry { public Gizmo gizmo; public int kind; public float width; }

        private static int Kind(Gizmo g)
        {
            if (g == null || g is Command) return -1;
            for (Type t = g.GetType(); t != null; t = t.BaseType)
            {
                int i = Array.IndexOf(TargetNames, t.FullName);
                if (i >= 0) return i;
            }
            return -1;
        }
        private static void Report(Pawn pawn, List<Gizmo> list)
        {
            try
            {
                var parts = new List<string>();
                for (int i = 0; i < TargetNames.Length; i++)
                {
                    int count = list.Count(g => Kind(g) == i);
                    int visible = list.Count(g => Kind(g) == i && PanelVisible(g));
                    parts.Add(Labels[i] + "=" + visible + "/" + count);
                }
                Log.Message("[ResourceGizmoPanel] " + pawn.LabelShort + " (" + pawn.thingIDNumber + ") visible/received: " + string.Join(", ", parts.ToArray()) +
                    "; " + captureNote + "; " + providerNote + "; original gizmos=" + list.Count + "; mana textures=" + TextureStatus() +
                    "; forcedPsychic=" + (forcedPsychic != null) + "; non-command types=" + string.Join(", ", list.Where(g => g != null && !(g is Command)).Select(g => g.GetType().FullName).Distinct().ToArray()));
            }
            catch (Exception ex) { Log.Warning("[ResourceGizmoPanel] Diagnostic failed: " + ex.Message); }
        }
        private static string TextureStatus()
        {
            var t = AccessTools.TypeByName("ManaOdyssey.Hud.ManaBarTex");
            if (t == null) return "n/a";
            var f = AccessTools.Field(t, "Ready");
            return f != null && f.IsStatic ? Convert.ToString(f.GetValue(null)) : "unknown";
        }
        private static void SaveSettings()
        {
            try { if (PanelMod.Instance != null) PanelMod.Instance.WriteSettings(); }
            catch (Exception ex) { Log.Warning("[ResourceGizmoPanel] Settings write failed: " + ex.Message); }
        }

        // Independent data collection, with direct producer fallbacks only for missing
        // resources. All providers are read through their original gizmo APIs.
        private static void AddMissing(List<Gizmo> list, IEnumerable<Gizmo> source, string origin, List<string> notes)
        {
            if (source == null) return;
            foreach (Gizmo g in source)
            {
                int k = Kind(g);
                if (k < 0 || list.Any(x => Kind(x) == k && x.Visible)) continue;
                if (!g.Visible) continue;
                list.Add(g); notes.Add(Labels[k] + "<" + origin);
            }
        }
        private static void Capture(Pawn pawn)
        {
            if (capturePawn == pawn && captureFrame == Time.frameCount) return;
            capturePawn = pawn; captureFrame = Time.frameCount;
            captureList = new List<Gizmo>();
            forcedPsychic = null;
            var notes = new List<string>();
            providerNote = "";
            try { foreach (Gizmo g in pawn.GetGizmos()) if (g != null) captureList.Add(g); }
            catch (Exception ex) { notes.Add("Pawn.GetGizmos:" + ex.GetType().Name); }
            int fromPawn = captureList.Count(g => Kind(g) >= 0);
            if (pawn.IsColonistPlayerControlled)
            {
                foreach (ThingComp comp in pawn.AllComps)
                {
                    if (comp == null) continue;
                    string n = comp.GetType().FullName;
                    bool relevant = (n == "RimMurim.CompMartialArtist" && (!Has(0) || !Has(1))) ||
                                    (n == "ManaOdyssey.Core.CompManaCore" && !Has(2)) ||
                                    (n == "ManaOdyssey.CompDeathMagic" && !Has(3));
                    if (!relevant) continue;
                    try { AddMissing(captureList, comp.CompGetGizmosExtra(), n, notes); }
                    catch (Exception ex) { notes.Add(n + ":" + ex.GetType().Name); }
                }
                if (!Has(4) && ModsConfig.BiotechActive && pawn.genes != null)
                {
                    try
                    {
                        foreach (Gene gene in pawn.genes.GenesListForReading)
                            if (gene is Gene_Hemogen && gene.Active) AddMissing(captureList, gene.GetGizmos(), "Hemogen", notes);
                    }
                    catch (Exception ex) { notes.Add("Hemogen:" + ex.GetType().Name); }
                }
                // The provider can refuse a mana bar when no spell is castable. The real
                // CompManaCast is still the authoritative mana resource; never create a comp.
                RecoverMana(pawn, captureList, notes);
                RecoverPsychic(pawn, captureList, notes);
            }
            captureNote = "pawn resource gizmos=" + fromPawn + "; fallback=" + string.Join(",", notes.ToArray());
        }
        private static ThingComp FindComp(Pawn pawn, string name)
        {
            foreach (ThingComp comp in pawn.AllComps)
            {
                if (comp == null) continue;
                for (Type t = comp.GetType(); t != null; t = t.BaseType)
                    if (t.FullName == name) return comp;
            }
            return null;
        }
        private static object ReadProperty(object obj, string name)
        {
            if (obj == null) return null;
            var p = AccessTools.Property(obj.GetType(), name);
            return p == null ? null : p.GetValue(obj, null);
        }
        private static object ReadField(object obj, string name)
        {
            if (obj == null) return null;
            var f = AccessTools.Field(obj.GetType(), name);
            return f == null ? null : f.GetValue(obj);
        }
        private static string Flag(object obj) { return obj == null ? "n/a" : obj.ToString(); }
        private static void RecoverMana(Pawn pawn, List<Gizmo> list, List<string> notes)
        {
            if (Has(2)) { providerNote += "mana=original; "; return; }
            try
            {
                var core = FindComp(pawn, "ManaOdyssey.Core.CompManaCore");
                var cast = FindComp(pawn, "ManaOdyssey.CompManaCast");
                // Read the existing mage flag instead of calling a method that rolls magic aptitude.
                object mage = ReadField(core, "mage");
                object rolled = ReadField(core, "rolled");
                providerNote += "mana(core=" + (core != null) + ",cast=" + (cast != null) + ",rolled=" + Flag(rolled) + ",mage=" + Flag(mage) + "); ";
                if (!(mage is bool) || !(bool)mage || cast == null) return;
                Type barType = AccessTools.TypeByName(TargetNames[2]);
                if (barType == null || !typeof(Gizmo).IsAssignableFrom(barType)) { notes.Add("mana:bar-type-missing"); return; }
                FieldInfo field = AccessTools.Field(barType, "comp");
                if (field == null || !field.FieldType.IsInstanceOfType(cast)) { notes.Add("mana:comp-field-mismatch"); return; }
                ManaCache cache = ManaBars.GetValue(cast, _ => new ManaCache());
                if (cache.gizmo == null)
                {
                    var bar = Activator.CreateInstance(barType, true) as Gizmo;
                    if (bar == null) { notes.Add("mana:constructor-failed"); return; }
                    field.SetValue(bar, cast);
                    cache.gizmo = bar;
                }
                AddMissing(list, new[] { cache.gizmo }, "direct CompManaCast", notes);
            }
            catch (Exception ex) { notes.Add("mana-direct:" + ex.GetType().Name + ":" + ex.Message); }
        }
        private static bool HasPsycast(Pawn pawn)
        {
            // Both supported vanilla versions store real abilities in this list.
            var list = ReadField(pawn.abilities, "abilities") as System.Collections.IEnumerable;
            if (list == null) return false;
            foreach (object ability in list)
            {
                var def = ReadField(ability, "def");
                object isPsycast = ReadProperty(def, "IsPsycast");
                if (isPsycast is bool && (bool)isPsycast) return true;
            }
            return false;
        }
        private static void RecoverPsychic(Pawn pawn, List<Gizmo> list, List<string> notes)
        {
            if (Has(5)) { providerNote += "psy=original; "; return; }
            if (!ModsConfig.RoyaltyActive || pawn.psychicEntropy == null) { providerNote += "psy(Royalty/tracker absent); "; return; }
            try
            {
                var tracker = pawn.psychicEntropy;
                bool need = tracker.NeedToShowGizmo(); // includes other mods' visibility patches
                bool link = tracker.Psylink != null;
                bool sensitive = tracker.IsPsychicallySensitive;
                bool hasPsycast = HasPsycast(pawn);
                bool entropy = tracker.EntropyValue > 0f;
                providerNote += "psy(need=" + need + ",link=" + link + ",sensitive=" + sensitive + ",psycast=" + hasPsycast + ",entropy=" + entropy + "); ";
                // Only bypass the visibility check for an actual psychic pawn. No psylink,
                // ability, entropy or focus is granted by this add-on.
                if (!need && !(sensitive && (link || hasPsycast || entropy))) return;
                // Do not rely on GetGizmo(), which can be replaced by a third-party patch,
                // nor on its cached type. Both supported vanilla DLLs expose this ctor.
                object oldCache = ReadField(tracker, "gizmo");
                providerNote += "psyCached=" + (oldCache == null ? "null" : oldCache.GetType().FullName) + "; ";
                PsychicCache cache = PsychicBars.GetValue(tracker, _ => new PsychicCache());
                if (cache.gizmo == null) cache.gizmo = new PsychicEntropyGizmo(tracker);
                Gizmo gizmo = cache.gizmo;
                if (Kind(gizmo) != 5) { notes.Add("psy:unexpected-type=" + gizmo.GetType().FullName); return; }
                providerNote += "psyNative(type=" + gizmo.GetType().FullName + ",rawVisible=" + RawVisible(gizmo) + ",panelVisible=True); ";
                // Bypass visibility only for this panel-owned, real-tracker gizmo.
                // Do not change global visibility patches, tracker cache, psylink,
                // psyfocus, entropy, or the original gizmo's state.
                forcedPsychic = gizmo;
                list.Add(gizmo);
                notes.Add("사이킥<direct native constructor (panel-only visibility override)");
            }
            catch (Exception ex) { notes.Add("psy-direct:" + ex.GetType().Name + ":" + ex.Message); }
        }
        private static bool Has(int kind) { return captureList.Any(g => Kind(g) == kind && PanelVisible(g)); }

        public static void OnMapGUI()
        {
            drawnKinds.Clear(); drawnPawn = null; drawnFrame = -1;
            var s = PanelMod.Settings;
            if (s == null || !s.enabled || Event.current == null || Event.current.type == EventType.Layout || Event.current.type == EventType.Used) return;
            try
            {
                if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || Find.Selector == null ||
                    !RimWorld.Planet.WorldRendererUtility.DrawingMap || Find.ScreenshotModeHandler.Active) return;
                if (Find.MainTabsRoot.OpenTab != null && Find.MainTabsRoot.OpenTab != MainButtonDefOf.Inspect) return;
                if (!announcedGui) { announcedGui = true; Log.Message("[ResourceGizmoPanel] v0.1.3 independent GUI reached."); }
                Pawn pawn = Find.Selector.SingleSelectedThing as Pawn;
                if (pawn == null) { dragging = false; lastPawn = -1; lastSignature = null; return; }
                if (pawn.thingIDNumber != lastPawn) { page = 0; dragging = false; lastSignature = null; lastPawn = pawn.thingIDNumber; }
                Capture(pawn);
                var selected = new List<Entry>();
                foreach (Gizmo g in captureList)
                {
                    int k = Kind(g);
                    if (k < 0 || !PanelVisible(g) || BadClasses.Contains(g.GetType().FullName) || selected.Any(e => e.kind == k)) continue;
                    if (k == 2 && TextureStatus() == "False") continue;
                    float w = Math.Max(NativeWidths[k], g.GetWidth(10000f));
                    if (float.IsInfinity(w) || float.IsNaN(w) || w > 400f) continue;
                    selected.Add(new Entry { gizmo = g, kind = k, width = w });
                }
                selected.Sort((a,b) => a.kind.CompareTo(b.kind));
                string signature = pawn.thingIDNumber + ":" + string.Join(",", selected.Select(e => e.kind.ToString()).ToArray()) + ":" + captureNote + ":" + providerNote;
                if (s.diagnostics && signature != lastSignature) { Report(pawn, captureList); lastSignature = signature; }
                // Draw a header even for zero resources, proving the independent route is alive.
                var state = new DrawState();
                var taken = DrawPanel(pawn, captureList, selected, s, 330f, state);
                if (taken != null)
                {
                    drawnPawn = pawn; drawnFrame = Time.frameCount;
                    foreach (Gizmo g in taken) drawnKinds.Add(Kind(g));
                }
                if (state.hover != null) state.hover.GizmoUpdateOnMouseover();
            }
            catch (Exception ex)
            {
                drawnKinds.Clear(); dragging = false;
                string err = ex.ToString();
                if (err != lastDrawError) { lastDrawError = err; Log.Error("[ResourceGizmoPanel] Independent panel error; original gizmos retained. " + err); }
            }
        }

        // Optional duplicate filter. If another UI replaces the vanilla grid, the
        // panel continues to work and original gizmos may be duplicated, not lost.
        public static void FilterGrid(ref IEnumerable<Gizmo> __0)
        {
            if (scopeDepth == 0) return;
            if (!announcedGrid) { announcedGrid = true; Log.Message("[ResourceGizmoPanel] v0.1.3 vanilla grid reached."); }
            var s = PanelMod.Settings;
            if (s == null || !s.enabled || !s.hideOriginal || drawnFrame != Time.frameCount || drawnKinds.Count == 0 || __0 == null) return;
            if (Find.Selector == null || Find.Selector.SingleSelectedThing != drawnPawn) return;
            try
            {
                var list = __0 as List<Gizmo> ?? __0.ToList(); __0 = list;
                __0 = list.Where(g => !drawnKinds.Contains(Kind(g))).ToList();
            }
            catch (Exception ex) { Log.Warning("[ResourceGizmoPanel] Optional filter failed: " + ex.Message); }
        }

        private static HashSet<Gizmo> DrawPanel(Pawn pawn, List<Gizmo> all, List<Entry> bars, PanelSettings s, float startX, DrawState state)
        {
            float gap = Mathf.Clamp(s.gap, 2f, 16f);
            float cell = Mathf.Max(212f, bars.Count == 0 ? 212f : bars.Max(e => e.width));
            float screenW = UI.screenWidth, screenH = UI.screenHeight;
            int fit = Mathf.FloorToInt((screenW - 2*Pad - 16 + gap)/(cell + gap));
            if (fit < 1 || screenH < 170f) return null;
            int cols = Math.Min(Math.Min(Math.Max(1, Math.Min(4, s.columns)), fit), Math.Max(1,bars.Count));
            // Keep the panel inside the playable viewport, even at high UI scale.
            int maxRows = Math.Max(1, Mathf.FloorToInt((screenH - 68f - Header - 2*Pad + gap)/(NativeHeight + gap)));
            int perPage = Math.Max(1, cols * maxRows);
            int pages = Math.Max(1,(bars.Count + perPage - 1)/perPage);
            page = Math.Max(0, Math.Min(page, pages - 1));
            int rows = Math.Min(maxRows, Math.Max(1,(bars.Count + cols - 1)/cols));
            float width = Math.Max(212f, cols*cell + (cols-1)*gap + 2*Pad);
            float height = Header + (s.collapsed ? 0 : 2*Pad + rows*NativeHeight + (rows-1)*gap);
            float defaultX = Math.Max(8, startX);
            float maxX = Math.Max(8, screenW - width - 8);
            float maxY = Math.Max(8, screenH - height - 42);
            float x = Mathf.Clamp(s.x < 0 ? defaultX : s.x, 8, maxX);
            float y = Mathf.Clamp(s.y < 0 ? 102f : s.y, 8, maxY);
            var ev = Event.current;
            if (dragging && ev.type == EventType.MouseDrag)
            {
                s.x = Mathf.Clamp(ev.mousePosition.x-dragOffset.x,8,maxX);
                s.y = Mathf.Clamp(ev.mousePosition.y-dragOffset.y,8,maxY);
                x = s.x; y = s.y; ev.Use();
            }
            if (dragging && (ev.rawType == EventType.MouseUp || ev.type == EventType.MouseUp))
            { dragging = false; SaveSettings(); if (ev.type != EventType.Used) ev.Use(); }
            Rect panel = new Rect(x,y,width,height);
            var oldColor = GUI.color; var oldFont = Text.Font; var oldAnchor = Text.Anchor; bool oldWrap = Text.WordWrap;
            var taken = new HashSet<Gizmo>(bars.Select(e => e.gizmo));
            try
            {
                GUI.color = Color.white; Text.Font = GameFont.Small; Text.Anchor = TextAnchor.MiddleLeft; Text.WordWrap = false;
                Widgets.DrawWindowBackground(panel);
                Rect title = new Rect(x+7,y+2,width-(pages > 1 ? 158 : 112),Header-4);
                Widgets.Label(title, "자원 v0.1.3 · " + bars.Count + (pages > 1 ? " · " + (page+1) + "/" + pages : ""));
                if (ev.type == EventType.MouseDown && ev.button == 0 && title.Contains(ev.mousePosition))
                { dragging = true; dragOffset = ev.mousePosition - new Vector2(x,y); ev.Use(); }
                if (pages > 1 && Widgets.ButtonText(new Rect(x+width-148,y+3,42,22), ">")) { page = (page+1)%pages; }
                if (Widgets.ButtonText(new Rect(x+width-101,y+3,43,22), "진단")) Report(pawn, all);
                if (Widgets.ButtonText(new Rect(x+width-54,y+3,47,22), s.collapsed ? "펼침" : "접기"))
                { s.collapsed = !s.collapsed; SaveSettings(); GenUI.AbsorbClicksInRect(panel); return taken; }
                if (!s.collapsed)
                {
                    if (bars.Count == 0) Widgets.Label(new Rect(x+Pad,y+Header+Pad,width-2*Pad,NativeHeight), "자원 없음 / 진단 버튼으로 확인");
                    // Page controls work with clicks or the mouse wheel.
                    if (pages > 1 && ev.type == EventType.ScrollWheel && panel.Contains(ev.mousePosition))
                    { page = (page + (ev.delta.y > 0 ? 1 : pages-1)) % pages; ev.Use(); }
                    int begin = page*perPage, end = Math.Min(bars.Count, begin+perPage);
                    for (int i=begin;i<end;i++)
                    {
                        Entry e = bars[i]; int local = i-begin;
                        float bx = x+Pad+(local%cols)*(cell+gap), by = y+Header+Pad+(local/cols)*(NativeHeight+gap);
                        try
                        {
                            GUI.color = Color.white; Text.Font = GameFont.Tiny; Text.Anchor = TextAnchor.UpperLeft; Text.WordWrap = true;
                            var result = e.gizmo.GizmoOnGUI(new Vector2(bx,by), e.width, new GizmoRenderParms { isFirst = i==begin });
                            if (result.State != GizmoState.Clear) state.hover = e.gizmo;
                            if (result.State == GizmoState.Interacted && result.InteractEvent != null && !e.gizmo.Disabled)
                                e.gizmo.ProcessInput(result.InteractEvent);
                            if (result.State == GizmoState.OpenedFloatMenu)
                            {
                                var options = e.gizmo.RightClickFloatMenuOptions;
                                if (options != null) { var opts = options.ToList(); if (opts.Count != 0) Find.WindowStack.Add(new FloatMenu(opts)); }
                            }
                        }
                        catch (Exception ex)
                        {
                            taken.Remove(e.gizmo);
                            if (BadClasses.Add(e.gizmo.GetType().FullName)) Log.Warning("[ResourceGizmoPanel] Native draw failed; returning " + e.gizmo.GetType().FullName + " to vanilla. " + ex);
                        }
                    }
                }
                GenUI.AbsorbClicksInRect(panel);
                return taken;
            }
            finally { GUI.color=oldColor; Text.Font=oldFont; Text.Anchor=oldAnchor; Text.WordWrap=oldWrap; }
        }
    }
}
