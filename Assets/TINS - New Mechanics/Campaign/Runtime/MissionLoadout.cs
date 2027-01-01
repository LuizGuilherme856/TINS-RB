using UnityEngine;
using System.Collections.Generic;

namespace TINS.Campaign
{
    internal sealed class MissionLoadout
    {
        private readonly Dictionary<CampaignSkillEffectType, Vector2> skillEffects = new();
        internal int FurnaceRank { get; private set; }
        internal float SuperCriticalChance { get; private set; }

        public Vector2 SkillEffect(CampaignSkillEffectType effect) =>
            skillEffects.TryGetValue(effect, out Vector2 value) ? value : Vector2.zero;

        internal void Configure(CampaignCatalog catalog, CampaignProfile profile, bool allowBlades,
            System.Action<CampaignSkill, Vector2> addDefense)
        {
            skillEffects.Clear();
            FurnaceRank = 0;
            SuperCriticalChance = 0f;
            if (catalog != null && catalog.skills != null)
            {
                foreach (CampaignSkill skill in catalog.skills)
                {
                    // Do not activate full-campaign effects in a demo profile.
                    if (skill == null || (CampaignEdition.Demo && !profile.IsSkillVisible(skill))) continue;
                    int rank = profile.Rank(skill.id);
                    if (skill.effectType == CampaignSkillEffectType.FlashRepulsion)
                        FurnaceRank = Mathf.Clamp(rank, 0, skill.maximumRank);
                    Vector2 effect = skill.EffectAtRank(rank);
                    if (rank <= 0 || effect == Vector2.zero) continue;
                    skillEffects[skill.effectType] = SkillEffect(skill.effectType) + effect;
                    if (skill.effectType == CampaignSkillEffectType.SuperCritical)
                        SuperCriticalChance = Mathf.Max(SuperCriticalChance, Mathf.Clamp01(effect.x));
                    if (skill.effectType == CampaignSkillEffectType.MonkeyDecoy ||
                        skill.effectType == CampaignSkillEffectType.BladeTurret ||
                        (allowBlades && skill.effectType == CampaignSkillEffectType.GuardianBlades))
                    {
                        addDefense(skill, effect);
                    }
                }
            }
        }

        internal void Apply(Health actor, BeamMeleeUsesManager playerCharges, bool canFlash)
        {
            actor.SetExpeditionProtection(true, SkillEffect(CampaignSkillEffectType.ImpactResistance).x);
            Vector2 flashAreaEffect = SkillEffect(CampaignSkillEffectType.FlashArea);
            BeamMeleeAttack flash = actor.GetComponent<BeamMeleeAttack>();
            flash?.SetCampaignDurationMultiplier(1f + SkillEffect(CampaignSkillEffectType.FlashDuration).x);
            flash?.SetCampaignArea(flashAreaEffect.x, flashAreaEffect.y);

            if (playerCharges != null)
            {
                playerCharges.enabled = canFlash;
                if (canFlash)
                {
                    playerCharges.ConfigureMaximumUses(Mathf.Max(0, Mathf.RoundToInt(SkillEffect(CampaignSkillEffectType.FlashCapacity).x)));
                    float rechargeMultiplier = 1f - Mathf.Clamp(SkillEffect(CampaignSkillEffectType.FlashRecharge).x, 0f, 0.9f);
                    playerCharges.ConfigureRechargeDuration(FlashData.Shared.rechargeDuration * rechargeMultiplier);
                    playerCharges.RefillUses();
                }
            }

            actor.GetComponent<PlayerMovement>()?.SetCampaignSpeedMultiplier(1f + SkillEffect(CampaignSkillEffectType.MovementSpeed).x);
            if (SkillEffect(CampaignSkillEffectType.ExtraDash).x > 0f)
                foreach (MeleeManager action in actor.GetComponentsInChildren<MeleeManager>())
                    action.RefillCampaignDash();
        }

    }
}
