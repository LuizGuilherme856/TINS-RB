using System.Collections;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace TINS.Campaign
{
    // Keep the original numeric preference so existing saves and the settings scene agree.
    [System.Serializable, UnityEngine.Scripting.Preserve]
    public sealed class CampaignLocaleSelector : IStartupLocaleSelector
    {
        public Locale GetStartupLocale(ILocalesProvider locales) =>
            locales.GetLocale(CampaignText.SavedCode);
    }

    internal static class CampaignText
    {
        private const string Collection = "Campaign";
        // Indexes are part of existing saves. Append new languages at the end.
        internal static readonly string[] Codes = { "en", "zh-Hans", "pt-BR", "es-ES", "ru", "de", "fr", "ja", "pl", "ko" };
        internal static readonly string[] Names = { "English", "简体中文", "Português (Brasil)", "Español", "Русский", "Deutsch", "Français", "日本語", "Polski", "한국어" };
        private static string Code(int id) => (uint)id < Codes.Length ? Codes[id] : Codes[0];
        internal static string SavedCode => PlayerPrefs.HasKey("language")
            ? Code(PlayerPrefs.GetInt("language")) : SystemCode(Application.systemLanguage);

        internal static string SystemCode(SystemLanguage language) => language switch
        {
            SystemLanguage.Portuguese => "pt-BR",
            SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional => "zh-Hans",
            SystemLanguage.Spanish => "es-ES",
            SystemLanguage.Russian => "ru",
            SystemLanguage.German => "de",
            SystemLanguage.French => "fr",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Korean => "ko",
            _ => "en"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeginLoading()
        {
            selectedCode = null;
            selectedFont = null;
            _ = LocalizationSettings.InitializationOperation;
        }

        internal static IEnumerator Load()
        {
            var operation = LocalizationSettings.InitializationOperation;
            if (!operation.IsDone) yield return operation;
            if (operation.Status != AsyncOperationStatus.Succeeded)
                Debug.LogError(operation.OperationException);
        }

        internal static int CurrentIndex
        {
            get
            {
                var locale = LocalizationSettings.SelectedLocaleAsync;
                string code = locale.IsDone && locale.Result ? locale.Result.Identifier.Code : selectedCode ?? SavedCode;
                return Mathf.Max(0, System.Array.IndexOf(Codes, code));
            }
        }

        internal static void Select(int id)
        {
            if ((uint)id >= Codes.Length) return;
#if UNITY_EDITOR
            if (!LocalizationSettings.SelectedLocaleAsync.IsDone)
            {
                // Direct scene play can bypass the title's Addressables preload.
                selectedCode = Code(id);
                selectedFont = null;
                foreach (var language in Resources.FindObjectsOfTypeAll<LanguageData>())
                    language.SetLanguage(id, false);
                if (CanSavePreference)
                {
                    PlayerPrefs.SetInt("language", id);
                    PlayerPrefs.Save();
                }
                return;
            }
#endif
            var locale = LocalizationSettings.AvailableLocales.GetLocale(Code(id));
            if (!locale) return;
            // Keep the destination face available through the async locale change.
            selectedFont = FontFor(locale);
            selectedCode = locale.Identifier.Code;
            if (LocalizationSettings.SelectedLocale != locale)
                LocalizationSettings.SelectedLocale = locale;
            foreach (var source in Resources.FindObjectsOfTypeAll<LanguageData>())
                source.SetLanguage(id, false);
            if (!CanSavePreference) return;
            PlayerPrefs.SetInt("language", id);
            PlayerPrefs.Save();
        }

        internal static bool CanSavePreference
        {
            get
            {
#if UNITY_EDITOR
                return string.IsNullOrEmpty(UnityEditor.SessionState.GetString(CampaignProfile.PlaytestPathKey, ""));
#else
                return true;
#endif
            }
        }

        internal static void ChangeLanguage() => Select((CurrentIndex + 1) % Codes.Length);

        // String and font tables are preloaded before the title accepts input. Never block WebGL.
        private static TMPro.TMP_FontAsset selectedFont;
        private static string selectedCode;

        private static TMPro.TMP_FontAsset FontFor(Locale locale)
        {
            var table = LocalizationSettings.AssetDatabase.GetTableAsync("CampaignFonts", locale);
            if (!table.IsDone || !table.Result) return null;
            var font = table.Result.GetAssetAsync<TMPro.TMP_FontAsset>("UI");
            return font.IsDone ? font.Result : null;
        }

        internal static TMPro.TMP_FontAsset LocalizedFont
        {
            get
            {
                if (!Application.isPlaying) return null;
                var locale = LocalizationSettings.SelectedLocaleAsync;
                if (!locale.IsDone || !locale.Result) return selectedFont;
                string code = locale.Result.Identifier.Code;
                if (selectedFont && selectedCode == code) return selectedFont;
                if (!LocalizationSettings.InitializationOperation.IsDone) return null;
                selectedCode = code;
                return selectedFont = FontFor(locale.Result);
            }
        }

        internal static bool UsesLatinTheme(string code) =>
            code is "en" or "pt-BR" or "de" or "es-ES" or "fr" or "pl";

        internal static TMPro.TMP_FontAsset Face(TMPro.TMP_FontAsset original)
        {
            if (!Application.isPlaying) return original;
            var font = LocalizedFont;
            if (!font || selectedCode is "en" or "pt-BR") return original;
            if (UsesLatinTheme(selectedCode))
            {
                var theme = CampaignUITheme.Current;
                if (theme && original && (original == theme.display || original == theme.heading ||
                    original == theme.body || original == theme.readout)) return original;
            }
            return font;
        }

        private static StringTableEntry Entry(string key)
        {
#if UNITY_EDITOR
            // Designers can run a mission directly, bypassing the title's preload.
            if (!Application.isPlaying || !LocalizationSettings.InitializationOperation.IsDone)
            {
                string code = selectedCode ?? SavedCode;
                if (Application.isPlaying)
                {
                    var selected = LocalizationSettings.SelectedLocaleAsync;
                    if (selected.IsDone && selected.Result) code = selected.Result.Identifier.Code;
                }
                var table = UnityEditor.AssetDatabase.LoadAssetAtPath<StringTable>(
                    $"Assets/Localization/Campaign_{code}.asset");
                return table ? table.GetEntry(key) : null;
            }
#endif
            var locale = LocalizationSettings.SelectedLocaleAsync;
            if (!locale.IsDone || !locale.Result) return null;
            var handle = LocalizationSettings.StringDatabase.GetTableAsync(Collection, locale.Result);
            return handle.IsDone && handle.Result ? handle.Result.GetEntry(key) : null;
        }

        // Return raw templates for TMP.SetText and input tokens such as {DASH_BUTTON}.
        private static string Compose(string value)
        {
            // Bitmap TMP cannot position a separate accent over its base letter.
            if (value != null)
                foreach (char c in value)
                    if (c >= '\u0300' && c <= '\u036f') return value.Normalize();
            return value;
        }

        internal static string Find(string key) => Compose(Entry(key)?.Value);
        internal static string Get(string key) => Find(key) ?? key;
        internal static string Format(string key, params object[] values)
        {
            var entry = Entry(key);
            if (entry == null) return key;
#if UNITY_EDITOR
            // Direct Play in the ship can reach the wallet before the locale registry is ready.
            if (!Application.isPlaying || !LocalizationSettings.InitializationOperation.IsDone)
                return Compose(entry.GetLocalizedString(entry.Table.LocaleIdentifier.CultureInfo ??
                    System.Globalization.CultureInfo.InvariantCulture, values, null));
#endif
            return Compose(entry.GetLocalizedString(values));
        }

        internal static string FirstLightRequirement => CampaignText.Get("skill.requirement.first-light");

        // Localize the HUD only. Combat and audio still use the original enemy identifiers.
        internal static string EnemyName(string id) => id switch
        {
            "Massa de Olhos" => CampaignText.Get("enemy.mass.of.eyes"),
            "Sirene Ossuda" => CampaignText.Get("enemy.bone.siren"),
            "Aranha do Eclipse" => CampaignText.Get("enemy.eclipse.spider"),
            "Rastejante do Bosque" => CampaignText.Get("enemy.grove.crawler"),
            "Espinho Andante" => CampaignText.Get("enemy.walking.thorn"),
            "Eclipse Articulado" => CampaignText.Get("enemy.segmented.eclipse"),
            "Profeta da Brasa" => CampaignText.Get("enemy.ember.prophet"),
            "Corola Vigia" => CampaignText.Get("enemy.watchful.corolla"),
            "Colosso de Monitores" => CampaignText.Get("enemy.monitor.colossus"),
            "Pretinho" => CampaignText.Get("enemy.shade"),
            "Flutuante" => CampaignText.Get("enemy.floater"),
            _ => id
        };

        // Captions authored in the ship scene, before dynamic labels bind.
        internal static string SceneCaption(string text) => text switch
        {
            "MAPA DE EXPEDIÇÕES" => CampaignText.Get("ship.expedition.map"),
            "ÁRVORE DE HABILIDADES" => CampaignText.Get("ship.skill.tree"),
            "RECOMPENSA POR VITÓRIA" => CampaignText.Get("ship.victory.reward"),
            "Arraste para mover  ·  Roda do mouse para zoom" => CampaignText.Get("ship.drag.to.move.scroll.to.zoom"),
            "Expedições" => CampaignText.Get("ship.expeditions"),
            "Disponível" => CampaignText.Get("ship.available"),
            "Purificado" => CampaignText.Get("ship.purified"),
            "Bloqueado" => CampaignText.Get("ship.locked"),
            "Centralizar" => CampaignText.Get("ship.center"),
            "Zoom" => CampaignText.Get("ship.zoom"),
            "Arrastar" => CampaignText.Get("ship.drag"),
            "Fechar" => CampaignText.Get("ship.close"),
            "FECHAR" => CampaignText.Get("ship.close.caps"),
            "Voltar" => CampaignText.Get("ship.back"),
            "VOLTAR" => CampaignText.Get("ship.back.caps"),
            "Reiniciar melhorias" => CampaignText.Get("ship.reset.skills"),
            "REEMBOLSAR" => CampaignText.Get("ship.refund"),
            "COMPRAR" => CampaignText.Get("ship.buy"),
            _ => text
        };
    }
}
