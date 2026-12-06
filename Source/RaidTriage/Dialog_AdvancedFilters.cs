using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace RaidTriage
{
    public class Dialog_AdvancedFilters : Window
    {
        private const float TitleHeight = 40f;
        private const float TraitRowHeight = 24f;
        private const float RemoveButtonSize = 16f;

        private readonly MainTabWindow_Triage tab;
        private Vector2 scrollPosition;
        private float lastContentHeight;

        public Dialog_AdvancedFilters(MainTabWindow_Triage tab)
        {
            this.tab = tab;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            draggable = true;
        }

        public override Vector2 InitialSize => new Vector2(360f, 460f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 35f), "Advanced filters");
            Text.Font = GameFont.Small;

            Rect outRect = new Rect(inRect.x, inRect.y + TitleHeight, inRect.width, inRect.height - TitleHeight);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(lastContentHeight, outRect.height));

            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            bool before = tab.requireBionics;
            listing.CheckboxLabeled("Has bionics", ref tab.requireBionics,
                "Only show pawns with an artificial body part or implant");
            if (tab.requireBionics != before)
            {
                tab.FiltersChanged();
            }

            listing.GapLine();
            DoTraitSection(listing, "Required traits", "Only show pawns that have at least one of these traits.",
                tab.requiredTraits, tab.excludedTraits, "required");

            listing.GapLine();
            DoTraitSection(listing, "Excluded traits", "Hide pawns that have any of these traits.",
                tab.excludedTraits, tab.requiredTraits, "excluded");

            lastContentHeight = listing.CurHeight;
            listing.End();
            Widgets.EndScrollView();
        }

        private void DoTraitSection(Listing_Standard listing, string title, string tooltip,
            HashSet<TraitOption> selected, HashSet<TraitOption> other, string sectionWord)
        {
            Rect titleRect = listing.Label(title);
            TooltipHandler.TipRegion(titleRect, tooltip);

            if (selected.Count == 0)
            {
                GUI.color = Color.gray;
                listing.Label("  None");
                GUI.color = Color.white;
            }
            else
            {
                TraitOption? toRemove = null;
                foreach (TraitOption option in selected.OrderBy(o => o.label))
                {
                    Rect row = listing.GetRect(TraitRowHeight);
                    Widgets.DrawHighlightIfMouseover(row);
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(row.x + 8f, row.y, row.width - RemoveButtonSize - 12f, row.height), option.label);
                    Text.Anchor = TextAnchor.UpperLeft;

                    Rect removeRect = new Rect(row.xMax - RemoveButtonSize - 4f, row.y + (row.height - RemoveButtonSize) / 2f,
                        RemoveButtonSize, RemoveButtonSize);
                    if (Widgets.ButtonImage(removeRect, TexButton.Delete))
                    {
                        toRemove = option;
                    }
                    TooltipHandler.TipRegion(removeRect, "Remove");
                }
                if (toRemove.HasValue)
                {
                    selected.Remove(toRemove.Value);
                    tab.FiltersChanged();
                }
            }

            if (listing.ButtonText("Add..."))
            {
                string otherWord = sectionWord == "required" ? "excluded" : "required";
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                foreach (TraitOption option in TraitOption.All)
                {
                    if (selected.Contains(option))
                    {
                        continue;
                    }
                    if (other.Contains(option))
                    {
                        options.Add(new FloatMenuOption($"{option.label} ({otherWord})", null));
                        continue;
                    }
                    TraitOption captured = option;
                    options.Add(new FloatMenuOption(option.label, () =>
                    {
                        selected.Add(captured);
                        tab.FiltersChanged();
                    }));
                }
                if (options.Count == 0)
                {
                    options.Add(new FloatMenuOption("No traits available", null));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
        }
    }
}
