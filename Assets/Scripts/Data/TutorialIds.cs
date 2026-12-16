namespace Nevergreen.Data
{
    /// <summary>
    /// Canonical string IDs for TutorialPopUpData assets.
    /// Must match the <see cref="TutorialPopUpData.id"/> configured on each asset in Assets/Data/Tutorial Popup/.
    /// </summary>
    public static class TutorialIds
    {
        public const string Combat = "TUT_C_01";
        public const string ProtectCecilia = "TUT_C_02";
        public const string Formation = "TUT_C_03";
        public const string PartyManagement = "TUT_C_04";
        public const string Piles = "TUT_C_05";
        public const string Exhaustion = "TUT_C_06";

        public const string SustainYourParty = "TUT_E_02";
        public const string ScrapRooms = "TUT_E_03";
        public const string StatusEffects = "TUT_E_06";

        // For Future Steps (triggers awaiting missing architecture):
        // TUT_E_01 — Early game focus on damage (first marionette selection)
        // TUT_E_04 — Experiment with party composition (marionette selection on 2nd run)
        // TUT_E_05 — High threat targets (after 2 battles in mid run)
    }
}

