using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static class EnglishHistory
    {
        private const string HistoryMethod = "UpdateDialogHistory";
        private const string ColourStart = "<color=", SpeakerEnd = ":</color> ";
        internal static Func<MethodInfo> FindCounter = () =>
            AccessTools.DeclaredMethod(typeof(DialogUIManager), HistoryMethod, new[] { typeof(string) });
        internal static Func<MethodInfo> FindPhone = () =>
            AccessTools.DeclaredMethod(typeof(DialoguePhoneUIManager), HistoryMethod, new[] { typeof(string) });

        private static bool installed, shapeSaid;
        private static Func<bool> inEnglish;
        private static Func<string, string> translate;

        internal static void TryInstall()
        {
            MethodInfo counter = null, phone = null, rewrite = null;
            try
            {
                if (installed || !EnglishAdditions.Active)
                    return;
                MethodInfo translation = EnglishNames.FindTranslate(), english = EnglishNames.FindEnglish();
                if (translation == null && english == null)
                    return; // Station Economy may still be loading.
                counter = FindCounter();
                phone = FindPhone();
                if (!PatchShape.HistoryFits(counter) || !PatchShape.HistoryFits(phone)
                    || !PatchShape.TranslatorFits(translation) || !EnglishNames.EnglishGetterFits(english))
                {
                    Bridge.SayShape(ref shapeSaid,
                        "[Station Economy Compat] The Recorder or its translator has changed shape. "
                        + "The Recorder's English patch is off.");
                    return;
                }

                inEnglish = (Func<bool>)english.CreateDelegate(typeof(Func<bool>));
                translate = (Func<string, string>)translation.CreateDelegate(typeof(Func<string, string>));
                rewrite = AccessTools.Method(typeof(EnglishHistory), nameof(Rewrite));
                var transpiler = new HarmonyMethod(rewrite);
                var harmony = new Harmony(Bridge.HarmonyId);
                harmony.Patch(counter, transpiler: transpiler);
                harmony.Patch(phone, transpiler: transpiler);
                installed = true;
            }
            catch (Exception error)
            {
                Disable();
                if (rewrite != null)
                {
                    Bridge.Guard("removing the counter Recorder patch", () => Bridge.RemovePatch(counter, rewrite));
                    Bridge.Guard("removing the phone Recorder patch", () => Bridge.RemovePatch(phone, rewrite));
                }
                Bridge.Fault("installing Recorder English", error);
            }
        }

        internal static void Disable()
        {
            installed = false;
            inEnglish = null;
            translate = null;
        }

        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            // Start the game body with the line after Station Economy's speaker-name prefix has run.
            yield return new CodeInstruction(OpCodes.Ldarga_S, (byte)1);
            yield return new CodeInstruction(OpCodes.Call,
                AccessTools.Method(typeof(EnglishHistory), nameof(Translate)));
            foreach (CodeInstruction instruction in instructions)
                yield return instruction;
        }

        private static void Translate(ref string text)
        {
            try
            {
                if (!installed || !EnglishAdditions.Active || text == null
                    || !text.StartsWith(ColourStart, StringComparison.Ordinal))
                    return;
                int open = text.IndexOf('>', ColourStart.Length);
                int end = text.IndexOf('<', ColourStart.Length) - 1;
                if (open <= ColourStart.Length || end <= open + 1
                    || string.CompareOrdinal(text, end, SpeakerEnd, 0, SpeakerEnd.Length) != 0
                    || !EnglishPreviewRules.HasChinese(text) || !EnglishAdditions.On() || !inEnglish())
                    return;

                string speaker = text.Substring(open + 1, end - open - 1);
                string sentence = text.Substring(end + SpeakerEnd.Length);
                string englishSpeaker = translate(speaker);
                string englishSentence = translate(sentence);
                if (englishSpeaker != null && englishSentence != null
                    && (englishSpeaker != speaker || englishSentence != sentence))
                    text = text.Substring(0, open + 1) + englishSpeaker + SpeakerEnd + englishSentence;
            }
            catch (Exception error)
            {
                Bridge.Fault("translating the Recorder", error);
            }
        }
    }
}
