using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace YJ.ResourceGizmoPanel
{
    public sealed class PanelSettings : ModSettings
    {
        public bool enabled = true, collapsed = false, diagnostics = false;
        public int columns = 2;
        public float gap = 5f, x = -1f, y = -1f;
        public override void ExposeData()
        {
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref collapsed, "collapsed", false);
            Scribe_Values.Look(ref diagnostics, "diagnostics", false);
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
        }
        public override string SettingsCategory() { return "자원 기즈모 패널"; }
        public override void DoSettingsWindowContents(Rect rect)
        {
            var s = Settings;
            float y = rect.y + 10f;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "자원 게이지 분리", ref s.enabled); y += 34;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "기본 접힘 상태", ref s.collapsed); y += 34;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 28), "선택 림별 기즈모 진단 로그", ref s.diagnostics); y += 40;
            Widgets.Label(new Rect(rect.x, y, rect.width, 26), "최대 열 수: " + s.columns); y += 26;
            s.columns = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(rect.x, y, rect.width, 22), s.columns, 1, 4, false, null, "1", "4", 1)); y += 34;
            Widgets.Label(new Rect(rect.x, y, rect.width, 26), "간격: " + s.gap.ToString("0")); y += 26;
            s.gap = Widgets.HorizontalSlider(new Rect(rect.x, y, rect.width, 22), s.gap, 2, 16, false, null, "2", "16", 1); y += 34;
            if (Widgets.ButtonText(new Rect(rect.x, y, 220, 30), "패널 위치 초기화")) { s.x = s.y = -1; s.collapsed = false; PanelPatch.ResetPage(); }
            y += 40;
            Widgets.Label(new Rect(rect.x, y, rect.width, 100), "패널 제목을 드래그하여 이동할 수 있습니다.\n원본 게이지의 크기와 조작을 보존합니다. 공간이 부족하면 페이지로 나눕니다.\n문제가 생기면 자원 게이지 분리를 끄면 기존 배치로 돌아갑니다.");
        }
    }

    [StaticConstructorOnStartup]
    internal static class Bootstrap
    {
        static Bootstrap()
        {
            try
            {
                var grid = typeof(GizmoGridDrawer);
                var method = AccessTools.Method(grid, "DrawGizmoGrid", new Type[] {
                    typeof(IEnumerable<Gizmo>), typeof(float), typeof(Gizmo).MakeByRefType(),
                    typeof(Func<Gizmo,bool>), typeof(Func<Gizmo,bool>), typeof(Func<Gizmo,bool>), typeof(bool) });
                var outer = AccessTools.Method(grid, "DrawGizmoGridFor", new Type[] { typeof(IEnumerable<object>), typeof(Gizmo).MakeByRefType() });
                if (method == null || outer == null) { Log.Warning("[ResourceGizmoPanel] DrawGizmoGrid API not found. Original UI unchanged."); return; }
                var h = new Harmony("yj.resourcegizmopanel");
                h.Patch(outer, prefix: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.EnterScope)),
                    finalizer: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.LeaveScope)));
                h.Patch(method, prefix: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.Prefix)) { priority = Priority.Last },
                    postfix: new HarmonyMethod(typeof(PanelPatch), nameof(PanelPatch.Postfix)) { priority = Priority.Last });
                Log.Message("[ResourceGizmoPanel] v0.1.0 patch installed. Six target gizmo classes; native renderer.");
            }
            catch (Exception ex) { Log.Error("[ResourceGizmoPanel] Installation failed; original UI retained. " + ex); }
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
        private static bool dragging, failed;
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
                    int visible = list.Count(g => Kind(g) == i && g.Visible);
                    parts.Add(Labels[i] + "=" + visible + "/" + count);
                }
                Log.Message("[ResourceGizmoPanel] " + pawn.LabelShort + " (" + pawn.thingIDNumber + ") visible/received: " + string.Join(", ", parts.ToArray()) +
                    "; original gizmos=" + list.Count + "; mana textures=" + TextureStatus() +
                    "; non-command types=" + string.Join(", ", list.Where(g => g != null && !(g is Command)).Select(g => g.GetType().FullName).Distinct().ToArray()));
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

        // Replace only this invocation's enumerable; never mutate the game's cached list.
        // Run before vanilla grouping/command shrinking. Original gizmos are reused, not recreated.
        public static void Prefix(ref IEnumerable<Gizmo> __0, float __1, out DrawState __state)
        {
            __state = null;
            var s = PanelMod.Settings;
            if (scopeDepth == 0 || failed || s == null || !s.enabled || __0 == null || Event.current == null || Event.current.type == EventType.Layout) return;
            try
            {
                if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || Find.Selector == null) return;
                Pawn pawn = Find.Selector.SingleSelectedThing as Pawn;
                if (pawn == null) { dragging = false; lastPawn = -1; lastSignature = null; return; }
                if (pawn.thingIDNumber != lastPawn) { page = 0; dragging = false; lastSignature = null; lastPawn = pawn.thingIDNumber; }
                var list = __0 as List<Gizmo> ?? __0.ToList();
                // Materialized enumerables may be single-use. Preserve their full contents even on fallback.
                __0 = list;
                var selected = new List<Entry>();
                foreach (Gizmo g in list)
                {
                    int k = Kind(g);
                    if (k < 0 || !g.Visible || BadClasses.Contains(g.GetType().FullName)) continue;
                    float w = Math.Max(NativeWidths[k], g.GetWidth(10000f));
                    if (float.IsInfinity(w) || float.IsNaN(w) || w > 400f) continue;
                    selected.Add(new Entry { gizmo = g, kind = k, width = w });
                }
                selected.Sort((a, b) => a.kind.CompareTo(b.kind));
                string signature = pawn.thingIDNumber + ":" + string.Join(",", selected.Select(e => e.kind.ToString()).ToArray());
                if (s.diagnostics && signature != lastSignature) { Report(pawn, list); lastSignature = signature; }
                if (selected.Count == 0) return;
                var state = new DrawState();
                HashSet<Gizmo> taken = DrawPanel(pawn, list, selected, s, __1, state);
                if (taken != null && taken.Count > 0)
                {
                    __0 = list.Where(g => !taken.Contains(g)).ToList();
                    __state = state;
                }
            }
            catch (Exception ex)
            {
                failed = true; dragging = false;
                Log.Error("[ResourceGizmoPanel] Panel disabled until restart. Original gizmos retained. " + ex);
            }
        }
        public static void Postfix(ref Gizmo __2, DrawState __state)
        {
            if (__state != null && __state.hover != null) __2 = __state.hover;
        }

        private static HashSet<Gizmo> DrawPanel(Pawn pawn, List<Gizmo> all, List<Entry> bars, PanelSettings s, float startX, DrawState state)
        {
            float gap = Mathf.Clamp(s.gap, 2f, 16f);
            float cell = Mathf.Max(212f, bars.Max(e => e.width));
            float screenW = UI.screenWidth, screenH = UI.screenHeight;
            int fit = Mathf.FloorToInt((screenW - 2*Pad - 16 + gap)/(cell + gap));
            if (fit < 1 || screenH < 170f) return null;
            int cols = Math.Min(Math.Min(Math.Max(1, Math.Min(4, s.columns)), fit), bars.Count);
            // Keep the panel inside the playable viewport, even at high UI scale.
            int maxRows = Math.Max(1, Mathf.FloorToInt((screenH - 68f - Header - 2*Pad + gap)/(NativeHeight + gap)));
            int perPage = Math.Max(1, cols * maxRows);
            int pages = (bars.Count + perPage - 1)/perPage;
            page = Math.Max(0, Math.Min(page, pages - 1));
            int rows = Math.Min(maxRows, (bars.Count + cols - 1)/cols);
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
                Widgets.Label(title, "자원 " + bars.Count + (pages > 1 ? " · " + (page+1) + "/" + pages : ""));
                if (ev.type == EventType.MouseDown && ev.button == 0 && title.Contains(ev.mousePosition))
                { dragging = true; dragOffset = ev.mousePosition - new Vector2(x,y); ev.Use(); }
                if (pages > 1 && Widgets.ButtonText(new Rect(x+width-148,y+3,42,22), ">")) { page = (page+1)%pages; }
                if (Widgets.ButtonText(new Rect(x+width-101,y+3,43,22), "진단")) Report(pawn, all);
                if (Widgets.ButtonText(new Rect(x+width-54,y+3,47,22), s.collapsed ? "펼침" : "접기"))
                { s.collapsed = !s.collapsed; SaveSettings(); GenUI.AbsorbClicksInRect(panel); return taken; }
                if (!s.collapsed)
                {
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
