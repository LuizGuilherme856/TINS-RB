using Kamgam.UGUIComponentsForSettings;
using TINS.Campaign;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class LanguageSelectionMenu : MonoBehaviour
{
    [SerializeField] private OptionsButtonUGUI languageButton;

    private void Start()
    {
        languageButton.SetOptions(CampaignText.Names);
        languageButton.SelectedIndex = CampaignText.CurrentIndex;
        languageButton.OnValueChanged += SetLanguage;
        LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
    }

    private void OnDestroy()
    {
        if (languageButton) languageButton.OnValueChanged -= SetLanguage;
        LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
    }

    private void LocaleChanged(Locale locale) => RefreshSelection();

    private void RefreshSelection()
    {
        int index = CampaignText.CurrentIndex;
        if (languageButton.SelectedIndex == index) return;
        // Changing the displayed index also raises OnValueChanged.
        languageButton.OnValueChanged -= SetLanguage;
        languageButton.SelectedIndex = index;
        languageButton.OnValueChanged += SetLanguage;
    }

    public void SetLanguage(int languageId)
    {
        CampaignText.Select(languageId);
    }
}
