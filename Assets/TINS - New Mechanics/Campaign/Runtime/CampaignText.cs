using UnityEngine;

namespace TINS.Campaign
{
    internal static class CampaignText
    {
        internal static Language Current { get; private set; } = Language.english;
        internal static bool English => Current == Language.english;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Initialize()
        {
            Current = PlayerPrefs.GetInt("language", 0) == 2 ? Language.portuguese : Language.english;
        }

        internal static void ChangeLanguage()
        {
            Current = English ? Language.portuguese : Language.english;
            // The editor's isolated journey tests must not change the player's preferences.
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(UnityEditor.SessionState.GetString(CampaignProfile.PlaytestPathKey, ""))) return;
#endif
            int id = English ? 0 : 2;
            foreach (var source in Resources.FindObjectsOfTypeAll<LanguageData>())
                source.SetLanguage(id, false);
            PlayerPrefs.SetInt("language", id);
            PlayerPrefs.Save();
        }

        internal static string Pick(string portuguese, string english) => English ? english : portuguese;

        internal static string FirstLightRequirement => Pick("Conclua Primeira luz em Dumont 14b.", "Complete First Light on Dumont 14b.");

        // Localize the HUD only. Combat and audio still use the original enemy identifiers.
        internal static string EnemyName(string id) => !English ? id : id switch
        {
            "Massa de Olhos" => "Mass of Eyes",
            "Sirene Ossuda" => "Bone Siren",
            "Aranha do Eclipse" => "Eclipse Spider",
            "Rastejante do Bosque" => "Grove Crawler",
            "Espinho Andante" => "Walking Thorn",
            "Eclipse Articulado" => "Segmented Eclipse",
            "Profeta da Brasa" => "Ember Prophet",
            "Corola Vigia" => "Watchful Corolla",
            "Colosso de Monitores" => "Monitor Colossus",
            "Pretinho" => "Shade",
            "Flutuante" => "Floater",
            _ => id
        };

        // Captions authored in the ship scene, before dynamic labels bind.
        internal static string SceneCaption(string text) => !English ? text : text switch
        {
            "MAPA DE EXPEDIÇÕES" => "EXPEDITION MAP",
            "ÁRVORE DE HABILIDADES" => "SKILL TREE",
            "RECOMPENSA POR VITÓRIA" => "VICTORY REWARD",
            "Arraste para mover  ·  Roda do mouse para zoom" => "Drag to move  ·  Scroll to zoom",
            "Expedições" => "Expeditions",
            "Disponível" => "Available",
            "Purificado" => "Purified",
            "Bloqueado" => "Locked",
            "Centralizar" => "Center",
            "Arrastar" => "Drag",
            "Fechar" => "Close",
            "FECHAR" => "CLOSE",
            "Voltar" => "Back",
            "VOLTAR" => "BACK",
            "Reiniciar melhorias" => "Reset skills",
            "REEMBOLSAR" => "REFUND",
            "COMPRAR" => "BUY",
            _ => text
        };
    }
}
