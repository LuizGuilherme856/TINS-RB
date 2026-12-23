using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TranslateText : MonoBehaviour
{
    [SerializeField] private LanguageData languageData;
    internal LanguageData LanguageSource => languageData;
    private TextMeshProUGUI textMesh;

    [SerializeField] private bool changeFontOnly = false, fontWithTexture = false, simpleFont = false,
        changeOnlyChineseFont = false;

    [SerializeField] private string localizationKey;
    [TextArea]
    [SerializeField] private string englishText, chineseText, portugueseText, spanishText;


    private void Awake()
    {
        textMesh= GetComponent<TextMeshProUGUI>();
        if(languageData == null)
        {
            Debug.Log($"Language Data esta nulo em {gameObject.name}. Procurando pelo assetFinder");
            languageData = AssetFinder.GetLanguageData();
        }
    }
    private void OnEnable()
    {
        languageData.OnLanguageChange += SetCurrentLanguageText;
        if (!string.IsNullOrEmpty(localizationKey))
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
        SetCurrentLanguageText();
    }

    private void OnDisable()
    {
        if (languageData) languageData.OnLanguageChange -= SetCurrentLanguageText;
        if (!string.IsNullOrEmpty(localizationKey))
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
    }

    private void LocaleChanged(UnityEngine.Localization.Locale locale) => SetCurrentLanguageText();

    private void SetCurrentLanguageText()
    {
        SetTranslatedText(languageData.currentLanguage);
        if(changeOnlyChineseFont && languageData.currentLanguage != Language.chinese && string.IsNullOrEmpty(localizationKey))
        {
            return;
        }

        textMesh.font = TINS.Campaign.CampaignText.Face(languageData.GetFont(fontWithTexture, simpleFont));
    }

    private void SetTranslatedText(Language language)
    {
        if (changeFontOnly) return;

        if (!string.IsNullOrEmpty(localizationKey))
        {
            var localized = TINS.Campaign.CampaignText.Find(localizationKey);
            if (localized != null)
            {
                textMesh.text = localized;
                return;
            }
        }

        switch (language)
        {
            case Language.english:
                textMesh.text = englishText;
                break;
            case Language.chinese:
                textMesh.text = chineseText;
                break;
            case Language.portuguese:
                textMesh.text = portugueseText;
                break;
            case Language.spanish:
                textMesh.text = spanishText;
                break;
            default:
                Debug.LogWarning("LANGUAGE NOT FOUND");
                textMesh.text = englishText;
                break;
        }
    }
}
