using UnityEngine;

namespace Nevergreen.Data
{
    /// <summary>
    /// Categorizes a tutorial popup as Core or Extra.
    /// </summary>
    public enum TutorialType
    {
        Core,
        Extra
    }

    /// <summary>
    /// ScriptableObject holding the content data for a single tutorial popup.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTutorialPopUp", menuName = "Nevergreen/Data/TutorialPopUp")]
    public class TutorialPopUpData : ScriptableObject
    {
        [Tooltip("Unique identifier for this tutorial popup.")]
        public string id;

        [Tooltip("Category of this tutorial popup (Core or Extra).")]
        public TutorialType type = TutorialType.Core;

        [Tooltip("Title displayed at the top of the tutorial popup.")]
        public string title;

        [Tooltip("Body text displayed in the tutorial popup.")]
        [TextArea(3, 8)]
        public string text;
    }
}

