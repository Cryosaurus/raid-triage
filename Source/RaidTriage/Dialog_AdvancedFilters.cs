using UnityEngine;
using Verse;

namespace RaidTriage
{
    public class Dialog_AdvancedFilters : Window
    {
        private readonly MainTabWindow_Triage tab;

        public Dialog_AdvancedFilters(MainTabWindow_Triage tab)
        {
            this.tab = tab;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            draggable = true;
        }

        public override Vector2 InitialSize => new Vector2(320f, 160f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 35f), "Advanced filters");
            Text.Font = GameFont.Small;

            Listing_Standard listing = new Listing_Standard();
            listing.Begin(new Rect(inRect.x, inRect.y + 40f, inRect.width, inRect.height - 40f));

            bool before = tab.requireBionics;
            listing.CheckboxLabeled("Has bionics", ref tab.requireBionics,
                "Only show pawns with an artificial body part or implant");

            listing.End();

            if (tab.requireBionics != before)
            {
                tab.FiltersChanged();
            }
        }
    }
}
