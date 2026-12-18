using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>How the documentation popup opens from the Inspector header.</summary>
    internal enum PopupOpenMethod
    {
        /// <summary>Opens after the pointer rests on the header, closes after it leaves.</summary>
        Hover = 0,

        /// <summary>Opens with a button in the header, closes when it loses focus.</summary>
        Button = 1,
    }

    /// <summary>Where the documentation popup opens.</summary>
    internal enum PopupPlacement
    {
        UnderHeader = 0,
        BesideInspector = 1,
    }

    /// <summary>
    /// Per-user settings, kept in EditorPrefs because they're a matter of taste rather than of the project: each person
    /// on a team picks how documentation shows in their own Inspector. Shown in Preferences > Assets Documentation.
    /// </summary>
    internal static class DocumentationPreferences
    {
        public const string PATH = "Preferences/Assets Documentation";

        private const string k_Prefix = "AssetsDocumentation.";
        private static readonly Color s_DefaultTint = new Color(0.35f, 0.75f, 0.65f, 0.3f);

        /// <summary>Raised when a preference changes, so open UI can follow.</summary>
        public static event Action Changed;

        /// <summary>The background of the Inspector header row of a documented object.</summary>
        public static Color Tint
        {
            get => ColorUtility.TryParseHtmlString(EditorPrefs.GetString(k_Prefix + "Tint", string.Empty), out Color color) ? color : s_DefaultTint;
            set => Set("Tint", "#" + ColorUtility.ToHtmlStringRGBA(value));
        }

        public static PopupOpenMethod OpenMethod
        {
            get => (PopupOpenMethod)EditorPrefs.GetInt(k_Prefix + "OpenMethod", (int)PopupOpenMethod.Hover);
            set => Set("OpenMethod", (int)value);
        }

        public static PopupPlacement Placement
        {
            get => (PopupPlacement)EditorPrefs.GetInt(k_Prefix + "Placement", (int)PopupPlacement.UnderHeader);
            set => Set("Placement", (int)value);
        }

        /// <summary>Seconds the pointer rests on the header before the popup opens.</summary>
        public static float OpenDelay
        {
            get => EditorPrefs.GetFloat(k_Prefix + "OpenDelay", 0.4f);
            set => Set("OpenDelay", Mathf.Max(0f, value));
        }

        /// <summary>Seconds after the pointer leaves the header and the popup before the popup closes.</summary>
        public static float CloseDelay
        {
            get => EditorPrefs.GetFloat(k_Prefix + "CloseDelay", 0.2f);
            set => Set("CloseDelay", Mathf.Max(0f, value));
        }

        private static void Set(string key, object value)
        {
            switch (value)
            {
                case int number:
                    EditorPrefs.SetInt(k_Prefix + key, number);
                    break;
                case float number:
                    EditorPrefs.SetFloat(k_Prefix + key, number);
                    break;
                default:
                    EditorPrefs.SetString(k_Prefix + key, value.ToString());
                    break;
            }

            Changed?.Invoke();
        }

        [SettingsProvider]
        private static SettingsProvider Create()
        {
            return new SettingsProvider(PATH, SettingsScope.User, new[] { "Documentation", "Inspector", "Popup" })
            {
                activateHandler = (searchContext, rootElement) => rootElement.Add(CreatePage()),
            };
        }

        private static VisualElement CreatePage()
        {
            var page = new VisualElement().WithClass("ad-page");
            PackageStyles.Add(page, "Common");
            page.Add(new Label("Assets Documentation").WithClass("ad-page__title"));

            var tint = new ColorField("Header Tint") { value = Tint, tooltip = "The background of the Inspector header of a documented object." };
            tint.RegisterValueChangedCallback(evt => Tint = evt.newValue);
            page.Add(tint);

            var method = new EnumField("Open Popup", OpenMethod) { tooltip = "Hover: rest the pointer on the header. Button: click the Docs button in the header." };
            var placement = new EnumField("Popup Placement", Placement) { tooltip = "Under the Inspector header, or beside the Inspector window." };
            var openDelay = new FloatField("Open Delay (s)") { value = OpenDelay, tooltip = "How long the pointer rests on the header before the popup opens." };
            var closeDelay = new FloatField("Close Delay (s)") { value = CloseDelay, tooltip = "How long after the pointer leaves before the popup closes." };
            method.RegisterValueChangedCallback(evt =>
            {
                OpenMethod = (PopupOpenMethod)evt.newValue;
                ShowDelays();
            });
            placement.RegisterValueChangedCallback(evt => Placement = (PopupPlacement)evt.newValue);
            openDelay.RegisterValueChangedCallback(evt => OpenDelay = evt.newValue);
            closeDelay.RegisterValueChangedCallback(evt => CloseDelay = evt.newValue);
            page.Add(method);
            page.Add(placement);
            page.Add(openDelay);
            page.Add(closeDelay);
            ShowDelays();
            return page;

            void ShowDelays()
            {
                DisplayStyle display = OpenMethod == PopupOpenMethod.Hover ? DisplayStyle.Flex : DisplayStyle.None;
                openDelay.style.display = display;
                closeDelay.style.display = display;
            }
        }
    }
}
