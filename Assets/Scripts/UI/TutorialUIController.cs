using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Nevergreen.Data;

namespace Nevergreen.UI
{
    /// <summary>
    /// Controller placed on the tutorial popup UI prefab.
    /// Populates title and body text from a <see cref="TutorialPopUpData"/> asset
    /// and notifies the manager when dismissed.
    /// </summary>
    public class TutorialUIController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button closeButton;

        private Action _onClosed;

        /// <summary>
        /// Populates the popup UI with tutorial data and binds the dismiss callback.
        /// </summary>
        public void Setup(TutorialPopUpData data, Action onClosed = null)
        {
            if (titleText != null)
            {
                titleText.text = data != null ? data.title : string.Empty;
            }

            if (bodyText != null)
            {
                bodyText.text = data != null ? data.text : string.Empty;
            }

            _onClosed = onClosed;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
        }

        private void HandleCloseClicked()
        {
            Action callback = _onClosed;
            _onClosed = null;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }

            callback?.Invoke();
        }

        private void OnDestroy()
        {
            _onClosed = null;
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }
    }
}

