using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HandleGameOverScreen : MonoBehaviour
{

    [SerializeField] private MMF_Player MMF_Player;

    [SerializeField] private bool isStartScreen = false;

    // A navigation hint must show the station from its very first paused frame.
    internal static void HideEntryCurtain(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var screen in FindObjectsByType<HandleGameOverScreen>(FindObjectsSortMode.None))
            if (screen.isStartScreen && screen.gameObject.scene == scene)
                screen.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        // Settings keeps the curtain animation, without RB's scene-change impact.
        if (gameObject.scene.name == TINS.Campaign.CampaignMainMenu.SettingsScene && MMF_Player)
            foreach (var feedback in MMF_Player.FeedbacksList)
                if (feedback is MMF_Sound) feedback.Active = false;
        if (!isStartScreen) return;
        // The first campaign hint pauses the world immediately. Keep the entry curtain moving.
        if (gameObject.scene.name == TINS.Campaign.CampaignTravel.BaseScene ||
            TINS.Campaign.CampaignTravel.IsMissionScene(gameObject.scene.name))
        {
            MMF_Player.ForceTimescaleMode = true;
            MMF_Player.ForcedTimescaleMode = TimescaleModes.Unscaled;
            MMF_Player.PlayerTimescaleMode = TimescaleModes.Unscaled;
        }
        MMF_Player.PlayFeedbacks();
    }





}
