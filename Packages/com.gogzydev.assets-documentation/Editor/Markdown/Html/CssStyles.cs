using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace AssetsDocumentation
{
    /// <summary>
    /// Reads the <c>style</c> attribute of an HTML tag and applies the supported CSS properties: to a block element's
    /// inline style, or as rich text tags around inline text.
    /// </summary>
    /// <remarks>
    /// Only a fixed subset is supported, chosen for documentation rather than layout: text colour, size and weight,
    /// alignment, backgrounds, spacing, size and borders. Anything else is reported and ignored, so a page never
    /// changes silently. Colour names are the ones Unity's <see cref="ColorUtility"/> knows.
    /// </remarks>
    internal static class CssStyles
    {
        /// <summary>The font size em and rem lengths are relative to.</summary>
        public const float BASE_FONT_SIZE = 12f;

        private static readonly Regex s_Length = new Regex(@"^(-?\d*\.?\d+)(px|%|em|rem|pt)?$", RegexOptions.Compiled);

        public static List<KeyValuePair<string, string>> ParseDeclarations(string style)
        {
            var declarations = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrWhiteSpace(style))
            {
                return declarations;
            }

            foreach (string part in style.Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string property = part.Substring(0, colon).Trim().ToLowerInvariant();
                string value = part.Substring(colon + 1).Replace("!important", string.Empty).Trim();
                if (property.Length > 0 && value.Length > 0)
                {
                    declarations.Add(new KeyValuePair<string, string>(property, value));
                }
            }

            return declarations;
        }

        /// <summary>Splits a value on whitespace outside parentheses: <c>1px solid rgb(1, 2, 3)</c> is three parts.</summary>
        public static List<string> SplitValues(string value)
        {
            var parts = new List<string>();
            var current = new StringBuilder();
            int depth = 0;
            foreach (char c in value)
            {
                depth += c == '(' ? 1 : c == ')' ? -1 : 0;
                if (char.IsWhiteSpace(c) && depth == 0)
                {
                    if (current.Length > 0)
                    {
                        parts.Add(current.ToString());
                        current.Clear();
                    }

                    continue;
                }

                current.Append(c);
            }

            if (current.Length > 0)
            {
                parts.Add(current.ToString());
            }

            return parts;
        }

        /// <summary>Reads <c>auto</c>, px, %, em, rem and pt; a number without a unit is px, as in HTML attributes.</summary>
        public static bool TryLength(string value, out StyleLength length)
        {
            value = value?.Trim().ToLowerInvariant() ?? string.Empty;
            if (value == "auto")
            {
                length = new StyleLength(StyleKeyword.Auto);
                return true;
            }

            length = default;
            Match match = s_Length.Match(value);
            if (!match.Success)
            {
                return false;
            }

            float number = float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            length = match.Groups[2].Value switch
            {
                "%" => new Length(number, LengthUnit.Percent),
                "em" or "rem" => new Length(number * BASE_FONT_SIZE, LengthUnit.Pixel),
                "pt" => new Length(number * 4f / 3f, LengthUnit.Pixel),
                _ => new Length(number, LengthUnit.Pixel),
            };
            return true;
        }

        /// <summary>Reads hex colours, <c>rgb()</c>, <c>rgba()</c>, <c>transparent</c> and the names Unity knows.</summary>
        public static bool TryColor(string value, out Color color)
        {
            value = value?.Trim().ToLowerInvariant() ?? string.Empty;
            if (value == "transparent")
            {
                color = Color.clear;
                return true;
            }

            if (value.StartsWith("rgb"))
            {
                return TryRgb(value, out color);
            }

            return ColorUtility.TryParseHtmlString(value, out color);
        }

        public static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGBA(color);

        /// <summary>Applies the <paramref name="style"/> of a block tag to <paramref name="element"/>.</summary>
        public static void ApplyToElement(VisualElement element, string tag, string style, List<string> problems)
        {
            bool? bold = null;
            bool? italic = null;
            foreach (KeyValuePair<string, string> declaration in ParseDeclarations(style))
            {
                if (!ApplyProperty(element.style, declaration.Key, declaration.Value, ref bold, ref italic))
                {
                    problems.Add(Unsupported(tag, declaration));
                }
            }

            if (bold.HasValue || italic.HasValue)
            {
                element.style.unityFontStyleAndWeight = (bold ?? false, italic ?? false) switch
                {
                    (true, true) => FontStyle.BoldAndItalic,
                    (true, false) => FontStyle.Bold,
                    (false, true) => FontStyle.Italic,
                    _ => FontStyle.Normal,
                };
            }
        }

        /// <summary>
        /// Turns the <paramref name="style"/> of an inline tag into rich text tags: returns the opening tags and the
        /// closing tags that end them.
        /// </summary>
        public static (string Open, string Close) ToRichText(string tag, string style, List<string> problems)
        {
            var open = new StringBuilder();
            var close = new StringBuilder();
            foreach (KeyValuePair<string, string> declaration in ParseDeclarations(style))
            {
                if (!AppendRichText(declaration.Key, declaration.Value, Wrap))
                {
                    problems.Add(Unsupported(tag, declaration));
                }
            }

            return (open.ToString(), close.ToString());

            void Wrap(string openTag, string closeTag)
            {
                open.Append(openTag);
                close.Insert(0, closeTag);
            }
        }

        private static string Unsupported(string tag, KeyValuePair<string, string> declaration) =>
            $"<{tag}>: the style '{declaration.Key}: {declaration.Value}' isn't supported here, so it's ignored.";

        private static bool AppendRichText(string property, string value, Action<string, string> wrap)
        {
            switch (property)
            {
                case "color":
                    return Wrapped(TryColor(value, out Color color), $"<color={Hex(color)}>", "</color>");
                case "background":
                case "background-color":
                    return Wrapped(TryColor(value, out Color background), $"<mark={Hex(background)}>", "</mark>");
                case "font-size":
                    if (!TryLength(value, out StyleLength size) || size.keyword != StyleKeyword.Undefined)
                    {
                        return false;
                    }

                    string unit = size.value.unit == LengthUnit.Percent ? "%" : "px";
                    wrap($"<size={size.value.value.ToString(CultureInfo.InvariantCulture)}{unit}>", "</size>");
                    return true;
                case "font-weight":
                    return TryBold(value, out bool bold) && (!bold || Wrapped(true, "<b>", "</b>"));
                case "font-style":
                    return value == "normal" || Wrapped(value is "italic" or "oblique", "<i>", "</i>");
                case "text-decoration":
                case "text-decoration-line":
                    foreach (string part in SplitValues(value))
                    {
                        bool known = part == "none"
                            || part == "underline" && Wrapped(true, "<u>", "</u>")
                            || part == "line-through" && Wrapped(true, "<s>", "</s>");
                        if (!known)
                        {
                            return false;
                        }
                    }

                    return true;
                default:
                    return false;
            }

            bool Wrapped(bool ok, string open, string close)
            {
                if (ok)
                {
                    wrap(open, close);
                }

                return ok;
            }
        }

        private static bool ApplyProperty(IStyle style, string property, string value, ref bool? bold, ref bool? italic)
        {
            switch (property)
            {
                case "color":
                    return TrySet(TryColor(value, out Color color), () => style.color = color);
                case "background":
                case "background-color":
                    return TrySet(TryColor(value, out Color background), () => style.backgroundColor = background);
                case "font-size":
                    return SetLength(value, length => style.fontSize = length);
                case "font-weight":
                    bool parsed = TryBold(value, out bool isBold);
                    bold = parsed ? isBold : bold;
                    return parsed;
                case "font-style":
                    italic = value is "italic" or "oblique";
                    return value is "italic" or "oblique" or "normal";
                case "text-align":
                    return TryTextAlign(value, out TextAnchor anchor) && TrySet(true, () => style.unityTextAlign = anchor);
                case "margin":
                    return SetFour(value, l => style.marginTop = l, l => style.marginRight = l, l => style.marginBottom = l, l => style.marginLeft = l);
                case "padding":
                    return SetFour(value, l => style.paddingTop = l, l => style.paddingRight = l, l => style.paddingBottom = l, l => style.paddingLeft = l);
                case "margin-top": return SetLength(value, l => style.marginTop = l);
                case "margin-right": return SetLength(value, l => style.marginRight = l);
                case "margin-bottom": return SetLength(value, l => style.marginBottom = l);
                case "margin-left": return SetLength(value, l => style.marginLeft = l);
                case "padding-top": return SetLength(value, l => style.paddingTop = l);
                case "padding-right": return SetLength(value, l => style.paddingRight = l);
                case "padding-bottom": return SetLength(value, l => style.paddingBottom = l);
                case "padding-left": return SetLength(value, l => style.paddingLeft = l);
                case "width": return SetLength(value, l => style.width = l);
                case "height": return SetLength(value, l => style.height = l);
                case "min-width": return SetLength(value, l => style.minWidth = l);
                case "max-width": return SetLength(value, l => style.maxWidth = l);
                case "min-height": return SetLength(value, l => style.minHeight = l);
                case "max-height": return SetLength(value, l => style.maxHeight = l);
                case "border":
                    return SetBorder(style, value);
                case "border-width":
                    return SetFour(value, l => style.borderTopWidth = Pixels(l), l => style.borderRightWidth = Pixels(l),
                        l => style.borderBottomWidth = Pixels(l), l => style.borderLeftWidth = Pixels(l));
                case "border-color":
                    return TrySet(TryColor(value, out Color border), () => SetBorderColor(style, border));
                case "border-radius":
                    return SetFour(value, l => style.borderTopLeftRadius = l, l => style.borderTopRightRadius = l,
                        l => style.borderBottomRightRadius = l, l => style.borderBottomLeftRadius = l);
                case "opacity":
                    return TrySet(float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float opacity), () => style.opacity = opacity);
                case "display":
                    return value switch
                    {
                        "none" => TrySet(true, () => style.display = DisplayStyle.None),
                        "block" or "flex" => TrySet(true, () => style.display = DisplayStyle.Flex),
                        _ => false,
                    };
                case "flex-direction":
                    return value switch
                    {
                        "row" => TrySet(true, () => style.flexDirection = FlexDirection.Row),
                        "column" => TrySet(true, () => style.flexDirection = FlexDirection.Column),
                        _ => false,
                    };
                case "white-space":
                    return value switch
                    {
                        "normal" => TrySet(true, () => style.whiteSpace = WhiteSpace.Normal),
                        "nowrap" => TrySet(true, () => style.whiteSpace = WhiteSpace.NoWrap),
                        _ => false,
                    };
                default:
                    return false;
            }
        }

        private static bool TrySet(bool ok, Action set)
        {
            if (ok)
            {
                set();
            }

            return ok;
        }

        private static bool SetLength(string value, Action<StyleLength> set) => TrySet(TryLength(value, out StyleLength length), () => set(length));

        // CSS 1 to 4 value shorthand: top, right, bottom, left.
        private static bool SetFour(string value, Action<StyleLength> top, Action<StyleLength> right, Action<StyleLength> bottom, Action<StyleLength> left)
        {
            List<string> parts = SplitValues(value);
            if (parts.Count < 1 || parts.Count > 4)
            {
                return false;
            }

            var lengths = new StyleLength[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                if (!TryLength(parts[i], out lengths[i]))
                {
                    return false;
                }
            }

            StyleLength t = lengths[0];
            StyleLength r = parts.Count > 1 ? lengths[1] : t;
            StyleLength b = parts.Count > 2 ? lengths[2] : t;
            StyleLength l = parts.Count > 3 ? lengths[3] : r;
            top(t);
            right(r);
            bottom(b);
            left(l);
            return true;
        }

        private static bool SetBorder(IStyle style, string value)
        {
            foreach (string part in SplitValues(value))
            {
                if (part == "none")
                {
                    style.borderTopWidth = style.borderRightWidth = style.borderBottomWidth = style.borderLeftWidth = 0;
                }
                else if (TryLength(part, out StyleLength width))
                {
                    style.borderTopWidth = style.borderRightWidth = style.borderBottomWidth = style.borderLeftWidth = Pixels(width);
                }
                else if (TryColor(part, out Color color))
                {
                    SetBorderColor(style, color);
                }
                else if (part is not ("solid" or "dashed" or "dotted" or "double"))
                {
                    // UI Toolkit draws every border solid, so the line style is accepted and has no effect.
                    return false;
                }
            }

            return true;
        }

        private static void SetBorderColor(IStyle style, Color color) =>
            style.borderTopColor = style.borderRightColor = style.borderBottomColor = style.borderLeftColor = color;

        private static float Pixels(StyleLength length) => length.value.unit == LengthUnit.Pixel ? length.value.value : 0f;

        private static bool TryBold(string value, out bool bold)
        {
            switch (value)
            {
                case "bold":
                case "bolder":
                    bold = true;
                    return true;
                case "normal":
                case "lighter":
                    bold = false;
                    return true;
            }

            bool parsed = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int weight);
            bold = parsed && weight >= 600;
            return parsed;
        }

        private static bool TryTextAlign(string value, out TextAnchor anchor)
        {
            switch (value)
            {
                case "left":
                case "start":
                case "justify":
                    anchor = TextAnchor.UpperLeft;
                    return true;
                case "center":
                    anchor = TextAnchor.UpperCenter;
                    return true;
                case "right":
                case "end":
                    anchor = TextAnchor.UpperRight;
                    return true;
                default:
                    anchor = default;
                    return false;
            }
        }

        private static bool TryRgb(string value, out Color color)
        {
            color = default;
            int open = value.IndexOf('(');
            int close = value.LastIndexOf(')');
            if (open < 0 || close < open)
            {
                return false;
            }

            string[] parts = value.Substring(open + 1, close - open - 1).Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is < 3 or > 4)
            {
                return false;
            }

            var channels = new[] { 0f, 0f, 0f, 1f };
            for (int i = 0; i < parts.Length; i++)
            {
                bool percent = parts[i].EndsWith("%");
                if (!float.TryParse(parts[i].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                {
                    return false;
                }

                channels[i] = percent ? number / 100f : i < 3 ? number / 255f : number;
            }

            color = new Color(channels[0], channels[1], channels[2], channels[3]);
            return true;
        }
    }
}
