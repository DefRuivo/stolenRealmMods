using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RoguelikeCharacterSearchBar
{
    internal static class UiPlacement
    {
        private const float MaxWidth = 128f;
        private const float MinWidth = 68f;
        private const float BoxHeight = 30f;
        private const float Margin = 10f;

        internal static RectTransform FindTitle(Transform root, string title)
        {
            if (root == null || string.IsNullOrEmpty(title))
            {
                return null;
            }

            foreach (TextMeshProUGUI candidate in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (candidate == null || candidate.text != title)
                {
                    continue;
                }

                return candidate.rectTransform;
            }

            return null;
        }

        /// <summary>
        /// Clona o InputField nativo. Mantém a cópia oculta até o layout do jogo ter tamanho válido.
        /// </summary>
        internal static InputField CreateBox(InputField template, RectTransform header, string boxName, UnityAction<string> onChanged)
        {
            if (template == null || header == null)
            {
                return null;
            }

            GameObject box = Object.Instantiate(template.gameObject, header, false);
            box.SetActive(false);
            box.name = boxName;

            var rect = (RectTransform)box.transform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(MaxWidth, BoxHeight);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            LayoutElement layout = box.GetComponent<LayoutElement>();
            if (layout == null)
            {
                layout = box.AddComponent<LayoutElement>();
            }

            layout.ignoreLayout = true;

            InputField input = box.GetComponent<InputField>();
            if (input == null)
            {
                Plugin.Log.LogWarning("RCS: o modelo clonado nao tem InputField; caixa descartada.");
                Object.Destroy(box);
                return null;
            }

            input.onValueChanged = new InputField.OnChangeEvent();
            input.onEndEdit = new InputField.EndEditEvent();
            input.onSubmit = new InputField.SubmitEvent();
            input.onValidateInput = null;
            input.SetTextWithoutNotify(string.Empty);
            input.characterLimit = 32;
            input.contentType = InputField.ContentType.Standard;
            input.lineType = InputField.LineType.SingleLine;
            input.onValueChanged.AddListener(onChanged);
            SetPlaceholder(input, OptionsManager.Localize("Search"));
            if (input.placeholder != null && input.textComponent != null)
            {
                input.placeholder.color = input.textComponent.color;
            }
            return input;
        }

        internal static bool TryFitLeftOfTitle(RectTransform box, RectTransform title)
        {
            if (box == null || title == null || !(title.parent is RectTransform header) ||
                !(header.parent is RectTransform panel) || panel.rect.width <= 0f || title.rect.width <= 0f)
            {
                return false;
            }

            // Use the native panel and localized label bounds, not screen pixels. The native
            // header wraps the label, so anchoring to its right edge would cover that label.
            float left = header.InverseTransformPoint(panel.TransformPoint(panel.rect.xMin, 0f, 0f)).x + Margin;
            float right = header.InverseTransformPoint(title.TransformPoint(title.rect.xMin, 0f, 0f)).x - Margin;
            float width = Mathf.Min(MaxWidth, right - left);
            if (width < MinWidth) return false;

            Vector2 size = new Vector2(width, BoxHeight);
            Vector2 position = new Vector2(left + width - header.rect.xMax, 0f);
            if (box.sizeDelta != size) box.sizeDelta = size;
            if (box.anchoredPosition != position) box.anchoredPosition = position;
            return true;
        }

        internal static void SetPlaceholder(InputField input, string label)
        {
            Graphic placeholder = input.placeholder;
            if (placeholder == null)
            {
                return;
            }

            if (placeholder is TextMeshProUGUI tmp)
            {
                tmp.text = label;
                return;
            }

            if (placeholder is Text legacy)
            {
                legacy.text = label;
                return;
            }

            foreach (TextMeshProUGUI child in placeholder.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                child.text = label;
                return;
            }
        }
    }
}
