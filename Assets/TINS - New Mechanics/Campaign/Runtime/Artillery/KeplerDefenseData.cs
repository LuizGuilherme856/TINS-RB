using System;
using UnityEngine;

namespace TINS.Campaign
{
    [CreateAssetMenu(menuName = "TINS/Kepler orbital defense")]
    public sealed class KeplerDefenseData : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Min(0)] public float second;
            public bool right;
            [Tooltip("Altura em pixels acima do convés. Zero envia um Corredor.")]
            [Range(0, 235)] public int altitude;

            public Entry(float time, bool fromRight, int height = 0)
            {
                second = time;
                right = fromRight;
                altitude = height;
            }
        }

        [Header("Couraçada")]
        [Min(1)] public int hull = 240;
        [Min(1)] public float turnSpeed = 72;
        [Range(.1f, 1)] public float firingSpeed = .5f;
        [Min(1)] public float laserDps = 24;
        [Range(0, 3)] public float bloom = 1;
        [Header("Corredor")]
        [Min(1)] public int runnerHP = 18;
        [Min(1)] public float runSpeed = 70;
        [Min(1)] public int clawDamage = 6;
        [Min(.1f)] public float clawWindup = .43f;
        [Min(.1f)] public float clawRecovery = .97f;
        [Header("Atirador")]
        [Min(1)] public int flyerHP = 24;
        [Min(1)] public float flySpeed = 82.5f;
        [Min(1)] public int boltDamage = 8;
        [Min(1)] public float boltSpeed = 187.5f;
        [Min(.1f)] public float chargeTime = .6f;
        [Min(.1f)] public float recovery = 1.8f;

        [Header("Ondas")]
        [Min(.5f)] public float intermission = 2.4f;
        public Entry[] firstWave = { new(0, false), new(3, false), new(7, true), new(10, true) };
        public Entry[] secondWave = { new(0, true), new(2, false, 175), new(5, false), new(9, true), new(12, true, 210) };

        [Header("Cenário • 640 × 360")]
        public Texture2D[] sky;
        public Texture2D blockade, debris, ship, pilot, cannon, activeCannon;
        [Header("Animações • 8 × 2")]
        public Texture2D runner, flyer, projectile;
        [Header("Feixe")]
        public Shader additive;
        public Texture2D halo, core, emission, impact;
        [Header("Áudio")]
        public AudioClip sustain, swivel, burst, hit, bolt, warning;
    }
}
