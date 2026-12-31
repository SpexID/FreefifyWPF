using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Kawazu;
using TinyPinyin;

namespace Freefify
{
    public static class TextTransliterator
    {
        private static readonly ConcurrentDictionary<(string, bool), string?> Cache = new();
        private static readonly Lazy<KawazuConverter> Jp = new(CreateConverter);
        private static bool _errorShown;

        private static readonly Regex Kana = new(@"[\u3040-\u30FF]");
        private static readonly Regex CjkRun = new(@"[\u3040-\u30FF\u3400-\u9FFF々]+");
        private static readonly Regex HangulRun = new(@"[\uAC00-\uD7A3]+");

        /// Call once per song with all lyric lines.
        public static bool IsJapaneseSong(IEnumerable<string> lines) => lines.Any(l => Kana.IsMatch(l));

        public static string? Transliterate(string text, bool japaneseSong = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (Cache.TryGetValue((text, japaneseSong), out var cached)) return cached;

            try
            {
                // Turns half-width kana and full-width punctuation into normal forms
                string s = text.Normalize(NormalizationForm.FormKC);
                bool japanese = japaneseSong || Kana.IsMatch(s);

                s = CjkRun.Replace(s, m => " " + (japanese
                    ? Japanese(m.Value)
                    : PinyinHelper.GetPinyin(m.Value, " ").ToLowerInvariant()) + " ");
                s = HangulRun.Replace(s, m => Korean(m.Value));

                s = s.Replace('、', ',').Replace('。', '.').Replace('「', '"').Replace('」', '"');
                s = Regex.Replace(s, @"\s+", " ");
                s = Regex.Replace(s, @" ([,.!?;:\)])", "$1").Replace("( ", "(").Trim();

                string? result = s == text ? null : s;
                Cache[(text, japaneseSong)] = result;
                return result;
            }
            catch (Exception ex)
            {
                if (!_errorShown)
                {
                    _errorShown = true;
                    System.Windows.MessageBox.Show(ex.ToString(), "Transliteration error");
                }
                return null;
            }
        }

        // ── Japanese ──
        private static KawazuConverter CreateConverter()
        {
            var dic = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ipaDic");
            return Directory.Exists(dic) ? new KawazuConverter(dic) : new KawazuConverter();
        }

        private static readonly HashSet<string> Suffixes = new()
            { "te", "ta", "masu", "mashi", "masho", "u", "nai", "reru", "rare", "seru", "sase", "n" };

        private static string Japanese(string text)
        {
            string romaji = Task.Run(() => Jp.Value.Convert(text, To.Romaji, Mode.Spaced))
                                .GetAwaiter().GetResult();

            var words = new List<string>();
            foreach (var t in romaji.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (words.Count > 0 && Suffixes.Contains(t)) words[^1] += t;
                else words.Add(t);
            }

            return string.Join(" ", words.Select(w => w switch
            {
                "ha" => "wa", // particles
                "he" => "e",
                "wo" => "o",
                _ => KanaToRomaji(w) // converts any kana Kawazu left behind
            }));
        }

        private static readonly Dictionary<char, string> KanaTable = BuildKanaTable();

        private static Dictionary<char, string> BuildKanaTable()
        {
            const string kana = "アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヰヱヲンガギグゲゴザジズゼゾダヂヅデドバビブベボパピプペポヴ";
            var romaji = ("a i u e o ka ki ku ke ko sa shi su se so ta chi tsu te to na ni nu ne no " +
                          "ha hi fu he ho ma mi mu me mo ya yu yo ra ri ru re ro wa i e o n " +
                          "ga gi gu ge go za ji zu ze zo da ji zu de do ba bi bu be bo pa pi pu pe po vu").Split(' ');
            return kana.Select((c, i) => (c, r: romaji[i])).ToDictionary(x => x.c, x => x.r);
        }

        private static char ToKatakana(char c) => c >= 'ぁ' && c <= 'ゖ' ? (char)(c + 0x60) : c;

        private static string KanaToRomaji(string word)
        {
            var sb = new StringBuilder();
            bool doubleNext = false;

            for (int i = 0; i < word.Length; i++)
            {
                char c = ToKatakana(word[i]);

                if (c == 'ッ') { doubleNext = true; continue; }
                if (c == 'ー')
                {
                    if (sb.Length > 0) sb.Append(sb[^1]);
                    continue;
                }
                if (!KanaTable.TryGetValue(c, out var r)) { sb.Append(c == '・' ? ' ' : word[i]); continue; }

                // Combinations such as キャ, シュ, ファ, ティ
                if (i + 1 < word.Length)
                {
                    char next = ToKatakana(word[i + 1]);
                    int y = "ャュョ".IndexOf(next);
                    int v = "ァィゥェォ".IndexOf(next);

                    if (y >= 0 && r.Length > 1 && r.EndsWith('i'))
                    {
                        string stem = r[..^1];
                        r = stem + (stem is "sh" or "ch" or "j" ? "" : "y") + "auo"[y];
                        i++;
                    }
                    else if (v >= 0)
                    {
                        r = (r == "u" ? "w" : r[..^1]) + "aiueo"[v];
                        i++;
                    }
                }

                if (doubleNext) { sb.Append(r.StartsWith("ch") ? 't' : r[0]); doubleNext = false; }
                sb.Append(r);
            }
            return sb.ToString();
        }

        // ── Korean: Revised Romanization with the main sound-change rules ──
        private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        private static readonly string[] Cho = { "g","kk","n","d","tt","r","m","b","pp","s","ss","","j","jj","ch","k","t","p","h" };
        private static readonly string[] Jung = { "a","ae","ya","yae","eo","e","yeo","ye","o","wa","wae","oe","yo","u","wo","we","wi","yu","eu","ui","i" };
        private static readonly string[] Finals = { "","ㄱ","ㄲ","ㄱㅅ","ㄴ","ㄴㅈ","ㄴㅎ","ㄷ","ㄹ","ㄹㄱ","ㄹㅁ","ㄹㅂ","ㄹㅅ","ㄹㅌ","ㄹㅍ","ㄹㅎ","ㅁ","ㅂ","ㅂㅅ","ㅅ","ㅆ","ㅇ","ㅈ","ㅊ","ㅋ","ㅌ","ㅍ","ㅎ" };

        private static string Korean(string word)
        {
            var syl = word.Select(c => c - 0xAC00)
                .Select(i => (L: Initials[i / 588], V: i / 28 % 21, T: Finals[i % 28]))
                .ToArray();

            for (int i = 0; i < syl.Length; i++)
            {
                string t = syl[i].T;
                if (i == syl.Length - 1) { syl[i].T = Reduce(t); break; }

                char l = syl[i + 1].L;

                if (t.EndsWith('ㅎ'))
                {
                    string rest = t[..^1];
                    int k = "ㄱㄷㅈ".IndexOf(l);
                    if (k >= 0) { l = "ㅋㅌㅊ"[k]; t = rest; }
                    else if (l == 'ㅅ') { l = 'ㅆ'; t = rest; }
                    else if (l == 'ㅇ') t = rest;
                    else if (l == 'ㄴ' && rest == "") t = "ㄴ";
                }

                if (l == 'ㅇ' && t != "" && t != "ㅇ") // consonant moves to next syllable
                {
                    l = t[^1];
                    t = t[..^1];
                    if (syl[i + 1].V == 20) l = l == 'ㄷ' ? 'ㅈ' : l == 'ㅌ' ? 'ㅊ' : l;
                }
                else if (l == 'ㅎ' && t != "")
                {
                    int k = "ㄱㄷㅂㅈ".IndexOf(t[^1]);
                    if (k >= 0) { l = "ㅋㅌㅍㅊ"[k]; t = t[..^1]; }
                }

                t = Reduce(t);

                if (l == 'ㄹ' && t is "ㅁ" or "ㅇ") l = 'ㄴ';
                else if (l == 'ㄹ' && t is "ㄱ" or "ㅂ") { l = 'ㄴ'; t = t == "ㄱ" ? "ㅇ" : "ㅁ"; }
                else if (l == 'ㄹ' && t == "ㄴ") t = "ㄹ";
                else if (l == 'ㄴ' && t == "ㄹ") l = 'ㄹ';

                if (l is 'ㄴ' or 'ㅁ')
                    t = t switch { "ㄱ" => "ㅇ", "ㄷ" => "ㄴ", "ㅂ" => "ㅁ", _ => t };

                syl[i].T = t;
                syl[i + 1].L = l;
            }

            var sb = new StringBuilder();
            string prevT = "";
            foreach (var (l, v, t) in syl)
            {
                sb.Append(l == 'ㄹ' && prevT == "ㄹ" ? "l" : Cho[Initials.IndexOf(l)]);
                sb.Append(Jung[v]);
                sb.Append(t switch { "ㄱ" => "k", "ㄴ" => "n", "ㄷ" => "t", "ㄹ" => "l", "ㅁ" => "m", "ㅂ" => "p", "ㅇ" => "ng", _ => "" });
                prevT = t;
            }
            return sb.ToString();
        }

        private static string Reduce(string t) => t switch
        {
            "" => "",
            "ㄲ" or "ㅋ" or "ㄱㅅ" or "ㄹㄱ" => "ㄱ",
            "ㄴㅈ" or "ㄴㅎ" => "ㄴ",
            "ㅅ" or "ㅆ" or "ㅈ" or "ㅊ" or "ㅌ" or "ㅎ" => "ㄷ",
            "ㄹㅂ" or "ㄹㅅ" or "ㄹㅌ" or "ㄹㅎ" => "ㄹ",
            "ㄹㅁ" => "ㅁ",
            "ㅍ" or "ㅂㅅ" or "ㄹㅍ" => "ㅂ",
            _ => t
        };
    }
}