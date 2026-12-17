using System.Collections.Generic;
using UnityEngine;
using TINS.Campaign;

/// <summary>Builds the campaign inventory and equips the player's choice from the ship.</summary>
[DefaultExecutionOrder(900)]
public sealed class EnsureStartingPistol : MonoBehaviour
{
    [SerializeField] private GunInventory gunInventory;
    [SerializeField] private GunData startingPistol;

    private void Start()
    {
        // The shared player restores its legacy inventory before the campaign equips it.
        var ship = CampaignBaseController.Active;
        if (ship != null) Equip(ship.Catalog, ship.Profile);
    }

    internal readonly struct Choice
    {
        public readonly GunData Gun;
        public readonly CampaignSkill Unlock;
        public string Id => Unlock ? Unlock.id : string.Empty;
        public string Name => Unlock ? Unlock.displayName : Gun.GetName(Language.portuguese);
        public string Description => Unlock ? Unlock.Description : CampaignText.Pick(Gun.GetDescription(Language.portuguese), "It leaves a trail of ice crystals at the bottom of your backpack.");
        public Sprite Icon => Unlock && Unlock.icon ? Unlock.icon : Gun.buyIcon ? Gun.buyIcon : Gun.sprite;

        public Choice(GunData gun, CampaignSkill unlock = null)
        {
            Gun = gun;
            Unlock = unlock;
        }
    }

    // The rack and the mission must agree even after a refund in the same visit to the ship.
    internal List<Choice> Available(CampaignCatalog catalog, CampaignProfile profile)
    {
        var choices = new List<Choice>();
        if (!startingPistol) return choices;
        choices.Add(new Choice(startingPistol));
        if (catalog == null || catalog.skills == null || profile == null) return choices;
        var seen = new HashSet<GunData> { startingPistol };
        foreach (var skill in catalog.skills)
        {
            if (!skill || skill.effectType != CampaignSkillEffectType.WeaponUnlock || profile.Rank(skill.id) <= 0) continue;
            var gun = skill.GetUnlockedWeapon();
            if (gun && seen.Add(gun)) choices.Add(new Choice(gun, skill));
        }
        return choices;
    }

    public void Equip(CampaignCatalog catalog = null, CampaignProfile profile = null)
    {
        if (gunInventory == null) gunInventory = GetComponent<GunInventory>();
        if (gunInventory == null || startingPistol == null) return;
        if (catalog && GetComponentInChildren<GunManager>(true) is GunManager manager)
        {
            if (!TryGetComponent<CampaignHands>(out var hands)) hands = gameObject.AddComponent<CampaignHands>();
            hands.Bind(manager, startingPistol, catalog);
        }
        gunInventory.BeginCampaignLoadout(startingPistol);
        GunData selected = startingPistol;
        foreach (var choice in Available(catalog, profile))
        {
            if (choice.Gun == startingPistol) continue;
            gunInventory.GetGuns().Add(choice.Gun);
            if (choice.Id == profile.SelectedWeaponSkillId) selected = choice.Gun;
        }
        gunInventory.EnsureStartingGunEquipped(selected);
    }
}
