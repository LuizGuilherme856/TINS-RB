using UnityEngine;

namespace TINS.Campaign
{
    [CreateAssetMenu(menuName = "TINS/Sacrifício")]
    public sealed class SacrificeData : ScriptableObject
    {
        [Header("Coração")]
        public Sprite heart;
        [Min(1)] public float health = 105;
        [Range(1, 5), Tooltip("O coração se fecha quando perde um segmento. Use 1 para permitir a destruição na primeira abertura.")]
        public int segments = 3;
        [Min(1)] public float sealedSeconds = 7;
        [Min(.5f)] public float vulnerableSeconds = 4;
        [Min(1)] public float contactRadius = 1.45f;
        [Min(3)] public float lightRadius = 6;
        [Min(1), Tooltip("Tempo até a pressão máxima da horda, em segundos.")]
        public float rampSeconds = 75;

        [Header("Nascimento")]
        [Min(1)] public int birthLimit = 100;
        [Min(1)] public int smallOffering = 4;
        [Min(1)] public int mediumOffering = 10;
        [Min(1)] public int largeOffering = 16;
        [Min(0), Tooltip("Massa mínima do Rigidbody2D para o porte médio.")]
        public float mediumMass = 8;
        [Min(0)] public float largeMass = 14;

        [Header("Áudio")]
        public AudioClip beat, echo, rupture, opening;

        private void OnValidate()
        {
            largeMass = Mathf.Max(mediumMass + .1f, largeMass);
            mediumOffering = Mathf.Max(smallOffering + 1, mediumOffering);
            largeOffering = Mathf.Max(mediumOffering + 1, largeOffering);
        }
    }
}
