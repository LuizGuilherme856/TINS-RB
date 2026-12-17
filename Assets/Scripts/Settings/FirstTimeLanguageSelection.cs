using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Choose the game language on first launch.
/// </summary>
public class FirstTimeLanguageSelection : MonoBehaviour
{
    public LanguageData languageData; // Reference to the LanguageData scriptable object that manages language settings
    private void Awake()
    {
        if (!PlayerPrefs.HasKey("language")) languageData.SetDefaultLanguage();
    }
}
