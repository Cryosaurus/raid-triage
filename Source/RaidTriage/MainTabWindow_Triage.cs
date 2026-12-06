using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace RaidTriage
{
    [StaticConstructorOnStartup]
    public class MainTabWindow_Triage : MainTabWindow
    {
        private const float RowHeight = 30f;
        private const float IconSize = 24f;
        private const float PassionIconSize = 14f;
        private const float RefreshIntervalSeconds = 0.25f;

        private const float NameX = IconSize + 8f;
        private const float NameWidth = 110f;
        private const float FactionX = NameX + NameWidth + 4f;
        private const float FactionWidth = 110f;
        private const float BleedX = FactionX + FactionWidth + 4f;
        private const float BleedWidth = 100f;
        private const float SkillsX = BleedX + BleedWidth + 8f;
        private const float SkillWidth = 60f;
        private const float ScrollBarWidth = 16f;
        private const float FilterFieldWidth = 36f;
        private const float FilterFieldHeight = 24f;
        private const int MaxSkillLevel = 20;

        private static readonly Color DisabledSkillColor = new Color(1f, 1f, 1f, 0.4f);
        private static readonly Texture2D SortAscendingIcon = ContentFinder<Texture2D>.Get("UI/Icons/Sorting");
        private static readonly Texture2D SortDescendingIcon = ContentFinder<Texture2D>.Get("UI/Icons/SortingDescending");
        private static readonly Texture2D AdvancedFiltersIcon = ContentFinder<Texture2D>.Get("UI/Buttons/Plus");
        private static readonly Color ActiveFilterColor = new Color(1f, 0.85f, 0.3f);

        private Vector2 scrollPosition;
        private List<Row> rows = new List<Row>();
        private float nextRefreshTime;
        private SkillDef sortSkill;
        private bool sortDescending;
        private int[] minSkillLevels;
        private string[] minSkillBuffers;
        internal bool requireBionics;
        internal readonly HashSet<TraitOption> requiredTraits = new HashSet<TraitOption>();
        internal readonly HashSet<TraitOption> excludedTraits = new HashSet<TraitOption>();

        private static List<SkillDef> skillDefsCached;

        private static List<SkillDef> SkillDefs => skillDefsCached ??= DefDatabase<SkillDef>.AllDefsListForReading
            .OrderByDescending(s => s.listOrder)
            .ToList();

        private static float ContentWidth => SkillsX + SkillDefs.Count * SkillWidth;

        public override Vector2 RequestedTabSize =>
            new Vector2(Mathf.Min(ContentWidth + ScrollBarWidth + Margin * 2f, UI.screenWidth), 500f);

        private class Row
        {
            public Pawn pawn;
            public string name;
            public string traitsTooltip;
            public string faction;
            public string bleedOut;
            public int ticksToBleedOut;
            public bool hasBionics;
            public SkillCell[] skills;
        }

        private class SkillCell
        {
            public string level;
            public int sortLevel = -1;
            public bool disabled;
            public PassionDisplay.Info passion;
            public string tooltip;
        }

        public override void PreOpen()
        {
            base.PreOpen();
            if (minSkillLevels == null || minSkillLevels.Length != SkillDefs.Count)
            {
                minSkillLevels = new int[SkillDefs.Count];
                minSkillBuffers = new string[SkillDefs.Count];
            }
            Refresh();
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (Time.realtimeSinceStartup >= nextRefreshTime)
            {
                Refresh();
            }

            Text.Font = GameFont.Small;

            float fixedHeight = 2f * RowHeight;
            Rect outRect = new Rect(inRect.x, inRect.y + fixedHeight, inRect.width, inRect.height - fixedHeight);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(ContentWidth, outRect.width - ScrollBarWidth), rows.Count * RowHeight);

            // Filters and header stay put vertically but follow the table's horizontal scroll.
            Rect band = new Rect(inRect.x, inRect.y, inRect.width - ScrollBarWidth, fixedHeight);
            Widgets.BeginGroup(band);
            DoFilters(new Rect(-scrollPosition.x, 0f, viewRect.width, RowHeight));
            DoHeader(new Rect(-scrollPosition.x, RowHeight, viewRect.width, RowHeight));
            Widgets.EndGroup();

            DoAdvancedFiltersButton(new Rect(
                inRect.xMax - ScrollBarWidth,
                inRect.y + (RowHeight - ScrollBarWidth) / 2f,
                ScrollBarWidth,
                ScrollBarWidth));

            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            for (int i = 0; i < rows.Count; i++)
            {
                DoRow(new Rect(0f, i * RowHeight, viewRect.width, RowHeight), rows[i], i);
            }
            Widgets.EndScrollView();
        }

        internal void FiltersChanged() => Refresh();

        private bool AnyAdvancedFilterActive =>
            requireBionics || requiredTraits.Count > 0 || excludedTraits.Count > 0;

        private void DoAdvancedFiltersButton(Rect rect)
        {
            Color baseColor = AnyAdvancedFilterActive ? ActiveFilterColor : Color.white;
            if (Widgets.ButtonImage(rect, AdvancedFiltersIcon, baseColor))
            {
                Dialog_AdvancedFilters open = Find.WindowStack.WindowOfType<Dialog_AdvancedFilters>();
                if (open != null)
                {
                    Find.WindowStack.Notify_ClickedInsideWindow(open);
                }
                else
                {
                    Find.WindowStack.Add(new Dialog_AdvancedFilters(this));
                }
            }
            TooltipHandler.TipRegion(rect, AnyAdvancedFilterActive ? "Advanced filters (active)" : "Advanced filters");
        }

        private void Refresh()
        {
            nextRefreshTime = Time.realtimeSinceStartup + RefreshIntervalSeconds;
            rows = DownedHumansOnMap()
                .Select(p => new Row
                {
                    pawn = p,
                    name = p.LabelShortCap,
                    traitsTooltip = TraitsTooltip(p),
                    faction = p.Faction?.Name ?? "No faction",
                    bleedOut = BleedOutLabel(p),
                    ticksToBleedOut = HealthUtility.TicksUntilDeathDueToBloodLoss(p),
                    hasBionics = p.health.hediffSet.hediffs.Any(h => h.def.countsAsAddedPartOrImplant),
                    skills = SkillDefs.Select(s => MakeSkillCell(p, s)).ToArray(),
                })
                .Where(PassesFilters)
                .ToList();

            if (sortSkill != null)
            {
                int column = SkillDefs.IndexOf(sortSkill);
                // Disabled skills sink in both directions; ties go to the pawn least likely to bleed out.
                IOrderedEnumerable<Row> sorted = rows.OrderBy(r => r.skills[column].sortLevel < 0);
                sorted = sortDescending
                    ? sorted.ThenByDescending(r => r.skills[column].sortLevel)
                    : sorted.ThenBy(r => r.skills[column].sortLevel);
                rows = sorted
                    .ThenByDescending(r => r.ticksToBleedOut)
                    .ThenBy(r => r.name)
                    .ToList();
            }
        }

        private bool PassesFilters(Row row)
        {
            if (requireBionics && !row.hasBionics)
            {
                return false;
            }
            if (requiredTraits.Count > 0 && !requiredTraits.Any(t => t.IsActiveOn(row.pawn)))
            {
                return false;
            }
            if (excludedTraits.Any(t => t.IsActiveOn(row.pawn)))
            {
                return false;
            }
            for (int i = 0; i < minSkillLevels.Length; i++)
            {
                // Disabled skills have sortLevel -1, so any non-zero minimum excludes them.
                if (minSkillLevels[i] > 0 && row.skills[i].sortLevel < minSkillLevels[i])
                {
                    return false;
                }
            }
            return true;
        }

        private void ClickSortColumn(SkillDef def)
        {
            if (sortSkill != def)
            {
                sortSkill = def;
                sortDescending = true;
            }
            else if (sortDescending)
            {
                sortDescending = false;
            }
            else
            {
                sortSkill = null;
            }
            Refresh();
        }

        private static List<Pawn> DownedHumansOnMap()
        {
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return new List<Pawn>();
            }
            return map.mapPawns.AllPawnsSpawned
                .Where(p => p.RaceProps.Humanlike && p.Downed)
                .OrderBy(p => HealthUtility.TicksUntilDeathDueToBloodLoss(p))
                .ThenBy(p => p.Faction != Faction.OfPlayer)
                .ThenBy(p => p.LabelShortCap)
                .ToList();
        }

        private static SkillCell MakeSkillCell(Pawn pawn, SkillDef def)
        {
            SkillRecord record = pawn.skills?.GetSkill(def);
            if (record == null)
            {
                return new SkillCell { level = "", disabled = true, tooltip = def.LabelCap };
            }
            if (record.TotallyDisabled)
            {
                return new SkillCell { level = "-", disabled = true, tooltip = $"{def.LabelCap}: disabled" };
            }

            PassionDisplay.Info passion = PassionDisplay.For(record.passion);
            string tooltip = $"{def.LabelCap}: {record.Level}";
            if (passion != null)
            {
                tooltip += $"\n{passion.label}";
            }
            return new SkillCell { level = record.Level.ToString(), sortLevel = record.Level, passion = passion, tooltip = tooltip };
        }

        private void DoFilters(Rect rect)
        {
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(rect.x, rect.y, SkillsX - 8f, rect.height), "Minimum skill");
            Text.Anchor = TextAnchor.UpperLeft;

            bool changed = false;
            for (int i = 0; i < SkillDefs.Count; i++)
            {
                Rect field = new Rect(
                    rect.x + SkillsX + i * SkillWidth + (SkillWidth - FilterFieldWidth) / 2f,
                    rect.y + (rect.height - FilterFieldHeight) / 2f,
                    FilterFieldWidth,
                    FilterFieldHeight);
                int before = minSkillLevels[i];
                Widgets.TextFieldNumeric(field, ref minSkillLevels[i], ref minSkillBuffers[i], 0, MaxSkillLevel);
                // TextFieldNumeric keeps the last value when the field is emptied; treat empty as no minimum.
                if (minSkillBuffers[i].NullOrEmpty())
                {
                    minSkillLevels[i] = 0;
                }
                TooltipHandler.TipRegion(field, $"Only show pawns with {SkillDefs[i].LabelCap} at or above this level.");
                changed |= minSkillLevels[i] != before;
            }
            if (changed)
            {
                Refresh();
            }
        }

        private void DoHeader(Rect rect)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(rect.x + NameX, rect.y, NameWidth, rect.height), "Name");
            Widgets.Label(new Rect(rect.x + FactionX, rect.y, FactionWidth, rect.height), "Faction");
            Widgets.Label(new Rect(rect.x + BleedX, rect.y, BleedWidth, rect.height), "Bleed out");

            Text.Anchor = TextAnchor.MiddleCenter;
            for (int i = 0; i < SkillDefs.Count; i++)
            {
                SkillDef def = SkillDefs[i];
                Rect cell = new Rect(rect.x + SkillsX + i * SkillWidth, rect.y, SkillWidth, rect.height);
                Widgets.DrawHighlightIfMouseover(cell);
                Widgets.Label(cell, def.LabelCap.Resolve().Truncate(cell.width));
                if (sortSkill == def)
                {
                    Texture2D arrow = sortDescending ? SortDescendingIcon : SortAscendingIcon;
                    GUI.DrawTexture(new Rect(cell.center.x - 5f, cell.yMax - 8f, 10f, 6f), arrow);
                }
                TooltipHandler.TipRegion(cell, $"{def.LabelCap}\n\nClick to sort.");
                if (Widgets.ButtonInvisible(cell))
                {
                    ClickSortColumn(def);
                }
            }
            Text.Anchor = TextAnchor.UpperLeft;

            Widgets.DrawLineHorizontal(rect.x, rect.yMax - 1f, rect.width);
        }

        private static void DoRow(Rect rect, Row row, int index)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(rect);
            }

            Rect selectRect = new Rect(rect.x, rect.y, NameX + NameWidth, rect.height);
            Widgets.DrawHighlightIfMouseover(selectRect);
            TooltipHandler.TipRegion(selectRect, row.traitsTooltip);
            if (Widgets.ButtonInvisible(selectRect) && row.pawn.Spawned)
            {
                CameraJumper.TryJumpAndSelect(row.pawn);
                Find.MainTabsRoot.EscapeCurrentTab(false);
            }

            Widgets.ThingIcon(new Rect(rect.x + 4f, rect.y + (RowHeight - IconSize) / 2f, IconSize, IconSize), row.pawn);

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(rect.x + NameX, rect.y, NameWidth, rect.height), row.name);
            Widgets.Label(new Rect(rect.x + FactionX, rect.y, FactionWidth, rect.height), row.faction);
            Widgets.Label(new Rect(rect.x + BleedX, rect.y, BleedWidth, rect.height), row.bleedOut);

            for (int i = 0; i < row.skills.Length; i++)
            {
                DoSkillCell(new Rect(rect.x + SkillsX + i * SkillWidth, rect.y, SkillWidth, rect.height), row.skills[i]);
            }
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static void DoSkillCell(Rect rect, SkillCell cell)
        {
            float textWidth = rect.width - PassionIconSize - 6f;
            Text.Anchor = TextAnchor.MiddleRight;
            if (cell.disabled)
            {
                GUI.color = DisabledSkillColor;
            }
            Widgets.Label(new Rect(rect.x, rect.y, textWidth, rect.height), cell.level);
            GUI.color = Color.white;

            if (cell.passion?.icon != null)
            {
                Rect iconRect = new Rect(rect.x + textWidth + 2f, rect.y + (rect.height - PassionIconSize) / 2f, PassionIconSize, PassionIconSize);
                GUI.DrawTexture(iconRect, cell.passion.icon);
            }
            else if (cell.passion != null)
            {
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(rect.x + textWidth + 2f, rect.y, PassionIconSize + 4f, rect.height), "?");
            }

            TooltipHandler.TipRegion(rect, cell.tooltip);
        }

        // Lists every trait with no cap: mods can give pawns far more than vanilla's 3, and tooltips size to fit.
        private static string TraitsTooltip(Pawn pawn)
        {
            List<Trait> traits = pawn.story?.traits?.allTraits;
            StringBuilder sb = new StringBuilder();
            if (traits.NullOrEmpty())
            {
                sb.AppendLine("No traits");
            }
            else
            {
                foreach (Trait trait in traits)
                {
                    sb.Append(trait.LabelCap);
                    if (trait.Suppressed)
                    {
                        sb.Append(" (suppressed)".Colorize(ColoredText.SubtleGrayColor));
                    }
                    sb.AppendLine();
                }
            }
            sb.AppendLine();
            sb.Append("Click to jump to pawn.");
            return sb.ToString();
        }

        private static string BleedOutLabel(Pawn pawn)
        {
            if (pawn.health.hediffSet.BleedRateTotal < 0.0001f)
            {
                return "Not bleeding";
            }
            return HealthUtility.TicksUntilDeathDueToBloodLoss(pawn).ToStringTicksToPeriod();
        }
    }
}
