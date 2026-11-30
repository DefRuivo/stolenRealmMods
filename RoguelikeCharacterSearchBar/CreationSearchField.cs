using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RoguelikeCharacterSearchBar
{
    /// <summary>Extensão lateral do catálogo. Não move nem redimensiona controles nativos.</summary>
    internal sealed class CreationSearchField : MonoBehaviour
    {
        private const float HorizontalInset = 18f;
        private const float VerticalInset = 10f;
        private InputField input;
        private CanvasGroup placeholder;
        private float placeholderAlpha;

        internal static CreationSearchField Create(RectTransform panel, RectTransform header,
            InputField template, string boxName, UnityAction<string> onChanged)
        {
            if (panel == null || header == null || template == null || template.textComponent == null ||
                !(template.transform is RectTransform nameRect) || nameRect.parent != panel)
            {
                return null;
            }

            var dock = new GameObject("RCS Search Dock (Creation)", typeof(RectTransform), typeof(LayoutElement));
            dock.SetActive(false);
            var dockRect = (RectTransform)dock.transform;
            // O filho sai pela esquerda do painel, fora do Scroll Rect e do cabeçalho.
            // A âncora segue o painel e não usa pixels fixos de uma resolução específica.
            dockRect.SetParent(panel, false);
            dockRect.anchorMin = dockRect.anchorMax = new Vector2(0f, 1f);
            dockRect.pivot = new Vector2(1f, 0.5f);
            float headerCenter = panel.InverseTransformPoint(header.TransformPoint(header.rect.center)).y;
            dockRect.anchoredPosition = new Vector2(0f, headerCenter - panel.rect.yMax);
            dockRect.sizeDelta = Vector2.Scale(nameRect.rect.size, nameRect.localScale)
                + new Vector2(2f * HorizontalInset, 2f * VerticalInset);
            dock.GetComponent<LayoutElement>().ignoreLayout = true;
            CopyPanelSkin(dock, panel.GetComponent<Image>());

            var search = Instantiate(template, dockRect, false);
            search.name = boxName;
            var rect = (RectTransform)search.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-HorizontalInset, 0f);
            // Preserve o retângulo E a escala (3x no prefab de nome): ali estão
            // o tamanho dos glifos e a espessura aparente real do cursor.
            rect.sizeDelta = nameRect.rect.size;
            rect.localScale = nameRect.localScale;
            rect.localRotation = Quaternion.identity;

            // Uma janela reaberta pode ter o renderer transitório do cursor do campo de nome.
            // O InputField da busca cria o próprio; nunca reutilize a cópia do renderer de nome.
            var oldCaret = search.transform.Find(template.name + " Input Caret");
            if (oldCaret != null)
            {
                oldCaret.gameObject.SetActive(false);
                Destroy(oldCaret.gameObject);
            }

            // Eventos novos descartam também os handlers persistentes do prefab de nome.
            search.onValueChanged = new InputField.OnChangeEvent();
            search.onEndEdit = new InputField.EndEditEvent();
            search.onSubmit = new InputField.SubmitEvent();
            search.onValidateInput = null;
            search.SetTextWithoutNotify(string.Empty);
            search.characterLimit = 32;
            search.contentType = InputField.ContentType.Standard;
            search.lineType = InputField.LineType.SingleLine;
            search.onValueChanged.AddListener(onChanged);

            var field = dock.AddComponent<CreationSearchField>();
            field.ConfigureFocus(search);
            search.gameObject.SetActive(true);
            dock.SetActive(true);
            return field;
        }

        private static void CopyPanelSkin(GameObject dock, Image source)
        {
            if (source == null) return;
            var image = dock.AddComponent<Image>();
            image.sprite = source.overrideSprite;
            image.type = source.type;
            image.fillCenter = source.fillCenter;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            image.color = source.color;
            image.material = source.material;
            image.raycastTarget = false;
        }

        private void ConfigureFocus(InputField search)
        {
            input = search;
            var textColor = input.textComponent.color;
            textColor.a = 1f;
            input.shouldActivateOnSelect = true;
            input.customCaretColor = true;
            input.caretColor = textColor;
            input.caretWidth = Mathf.Max(2, input.caretWidth);
            input.caretBlinkRate = input.caretBlinkRate > 0f ? input.caretBlinkRate : 0.85f;

            var graphic = input.placeholder;
            if (graphic == null) return;
            UiPlacement.SetPlaceholder(input, OptionsManager.Localize("Search"));
            // Mesma cor da tipografia nativa, com contraste para encontrar a barra sem foco.
            graphic.color = textColor;
            placeholder = graphic.GetComponent<CanvasGroup>();
            if (placeholder == null) placeholder = graphic.gameObject.AddComponent<CanvasGroup>();
            placeholderAlpha = placeholder.alpha;
        }

        private void LateUpdate()
        {
            if (input == null || placeholder == null) return;
            // O placeholder e o cursor de campo vazio são centralizados no prefab. O uGUI
            // mantém o placeholder habilitado enquanto vazio, inclusive com foco.
            float alpha = input.isFocused ? 0f : placeholderAlpha;
            if (placeholder.alpha != alpha) placeholder.alpha = alpha;
        }

        private void OnDisable()
        {
            if (placeholder != null) placeholder.alpha = placeholderAlpha;
        }
    }
}
