using UnityEngine;

namespace Nevergreen.Data
{
    /// <summary>
    /// ScriptableObject holding the content data for a single tutorial popup.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTutorialPopUp", menuName = "Nevergreen/Data/TutorialPopUp")]
    public class TutorialPopUpData : ScriptableObject
    {
        [Tooltip("Unique identifier for this tutorial popup.")]
        public string id;

        [Tooltip("Title displayed at the top of the tutorial popup.")]
        public string title;

        [Tooltip("Body text displayed in the tutorial popup.")]
        [TextArea(3, 8)]
        public string text;
    }
}

