using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// Met en forme le texte arabe pour les composants UI.Text classiques (Unity uGUI) :
/// ligatures Lam-Alef, formes contextuelles (isolee/initiale/mediane/finale),
/// et decoupage visuel RTL pour conserver l'ordre des lignes en multi-lignes.
/// </summary>
public static class HajjArabicText
{
    private readonly struct LetterForms
    {
        public readonly char isolated;
        public readonly char final;
        public readonly char initial;
        public readonly char medial;

        public LetterForms(char isolated, char final, char initial = '\0', char medial = '\0')
        {
            this.isolated = isolated;
            this.final = final;
            this.initial = initial;
            this.medial = medial;
        }
    }

    public static string ShapeForDisplay(string text, int maxCharsPerLine = 46)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
        List<string> visualLines = new List<string>(paragraphs.Length * 2);

        for (int p = 0; p < paragraphs.Length; p++)
        {
            string paragraph = paragraphs[p].Trim();
            if (string.IsNullOrEmpty(paragraph))
            {
                visualLines.Add(string.Empty);
                continue;
            }

            string[] logicalWords = paragraph.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> wrappedLines = WrapWords(logicalWords, maxCharsPerLine);

            for (int wLine = 0; wLine < wrappedLines.Count; wLine++)
            {
                string[] lineWords = wrappedLines[wLine].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                Array.Reverse(lineWords);

                for (int wordIndex = 0; wordIndex < lineWords.Length; wordIndex++)
                {
                    lineWords[wordIndex] = ShapeWord(lineWords[wordIndex]);
                }

                visualLines.Add(string.Join(" ", lineWords));
            }
        }

        return string.Join("\n", visualLines);
    }

    private static List<string> WrapWords(string[] words, int maxCharsPerLine)
    {
        List<string> lines = new List<string>();
        if (maxCharsPerLine <= 0 || words.Length == 0)
        {
            lines.Add(string.Join(" ", words));
            return lines;
        }

        StringBuilder current = new StringBuilder();
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            if (current.Length == 0)
            {
                current.Append(word);
            }
            else if (current.Length + 1 + word.Length <= maxCharsPerLine)
            {
                current.Append(' ').Append(word);
            }
            else
            {
                lines.Add(current.ToString());
                current.Clear();
                current.Append(word);
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines;
    }

    private static string ShapeWord(string word)
    {
        List<string> rawElements = GetTextElements(word);
        List<string> elements = MergeLamAlefLigatures(rawElements);
        List<string> shapedElements = new List<string>(elements.Count);

        for (int i = 0; i < elements.Count; i++)
        {
            string element = elements[i];
            if (!TryGetLetterForms(element[0], out LetterForms forms))
            {
                shapedElements.Add(element);
                continue;
            }

            bool joinsPrevious = i > 0 &&
                TryGetLetterForms(elements[i - 1][0], out LetterForms previous) &&
                previous.initial != '\0' &&
                forms.final != '\0';
            bool joinsNext = i + 1 < elements.Count &&
                TryGetLetterForms(elements[i + 1][0], out LetterForms next) &&
                forms.initial != '\0' &&
                next.final != '\0';

            char shapedCharacter = joinsPrevious
                ? joinsNext ? forms.medial : forms.final
                : joinsNext ? forms.initial : forms.isolated;

            shapedElements.Add(shapedCharacter + element.Substring(1));
        }

        shapedElements.Reverse();
        return string.Concat(shapedElements);
    }

    private static List<string> MergeLamAlefLigatures(List<string> elements)
    {
        List<string> merged = new List<string>(elements.Count);
        for (int i = 0; i < elements.Count; i++)
        {
            if (i + 1 < elements.Count && elements[i][0] == '\u0644')
            {
                char nextBase = elements[i + 1][0];
                char ligature = nextBase switch
                {
                    '\u0622' => '\uFEF5', // Lam + Alef Madda
                    '\u0623' => '\uFEF7', // Lam + Alef Hamza Above
                    '\u0625' => '\uFEF9', // Lam + Alef Hamza Below
                    '\u0627' => '\uFEFB', // Lam + Alef
                    _ => '\0'
                };

                if (ligature != '\0')
                {
                    merged.Add(ligature + elements[i].Substring(1) + elements[i + 1].Substring(1));
                    i++;
                    continue;
                }
            }

            merged.Add(elements[i]);
        }

        return merged;
    }

    private static List<string> GetTextElements(string word)
    {
        List<string> elements = new List<string>();
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(word);
        while (enumerator.MoveNext())
        {
            elements.Add(enumerator.GetTextElement());
        }

        return elements;
    }

    private static bool TryGetLetterForms(char character, out LetterForms forms)
    {
        switch (character)
        {
            case '\uFEF5': forms = new LetterForms('\uFEF5', '\uFEF6'); return true;
            case '\uFEF7': forms = new LetterForms('\uFEF7', '\uFEF8'); return true;
            case '\uFEF9': forms = new LetterForms('\uFEF9', '\uFEFA'); return true;
            case '\uFEFB': forms = new LetterForms('\uFEFB', '\uFEFC'); return true;

            case '\u0622': forms = new LetterForms('\uFE81', '\uFE82'); return true;
            case '\u0623': forms = new LetterForms('\uFE83', '\uFE84'); return true;
            case '\u0624': forms = new LetterForms('\uFE85', '\uFE86'); return true;
            case '\u0625': forms = new LetterForms('\uFE87', '\uFE88'); return true;
            case '\u0626': forms = new LetterForms('\uFE89', '\uFE8A', '\uFE8B', '\uFE8C'); return true;
            case '\u0627': forms = new LetterForms('\uFE8D', '\uFE8E'); return true;
            case '\u0628': forms = new LetterForms('\uFE8F', '\uFE90', '\uFE91', '\uFE92'); return true;
            case '\u0629': forms = new LetterForms('\uFE93', '\uFE94'); return true;
            case '\u062A': forms = new LetterForms('\uFE95', '\uFE96', '\uFE97', '\uFE98'); return true;
            case '\u062B': forms = new LetterForms('\uFE99', '\uFE9A', '\uFE9B', '\uFE9C'); return true;
            case '\u062C': forms = new LetterForms('\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0'); return true;
            case '\u062D': forms = new LetterForms('\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4'); return true;
            case '\u062E': forms = new LetterForms('\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8'); return true;
            case '\u062F': forms = new LetterForms('\uFEA9', '\uFEAA'); return true;
            case '\u0630': forms = new LetterForms('\uFEAB', '\uFEAC'); return true;
            case '\u0631': forms = new LetterForms('\uFEAD', '\uFEAE'); return true;
            case '\u0632': forms = new LetterForms('\uFEAF', '\uFEB0'); return true;
            case '\u0633': forms = new LetterForms('\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4'); return true;
            case '\u0634': forms = new LetterForms('\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8'); return true;
            case '\u0635': forms = new LetterForms('\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC'); return true;
            case '\u0636': forms = new LetterForms('\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0'); return true;
            case '\u0637': forms = new LetterForms('\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4'); return true;
            case '\u0638': forms = new LetterForms('\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8'); return true;
            case '\u0639': forms = new LetterForms('\uFEC9', '\uFECA', '\uFECB', '\uFECC'); return true;
            case '\u063A': forms = new LetterForms('\uFECD', '\uFECE', '\uFECF', '\uFED0'); return true;
            case '\u0641': forms = new LetterForms('\uFED1', '\uFED2', '\uFED3', '\uFED4'); return true;
            case '\u0642': forms = new LetterForms('\uFED5', '\uFED6', '\uFED7', '\uFED8'); return true;
            case '\u0643': forms = new LetterForms('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC'); return true;
            case '\u0644': forms = new LetterForms('\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0'); return true;
            case '\u0645': forms = new LetterForms('\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4'); return true;
            case '\u0646': forms = new LetterForms('\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8'); return true;
            case '\u0647': forms = new LetterForms('\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC'); return true;
            case '\u0648': forms = new LetterForms('\uFEED', '\uFEEE'); return true;
            case '\u0649': forms = new LetterForms('\uFEEF', '\uFEF0'); return true;
            case '\u064A': forms = new LetterForms('\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4'); return true;
            case '\u0621': forms = new LetterForms('\uFE80', '\0'); return true;
            default:
                forms = default;
                return false;
        }
    }
}
