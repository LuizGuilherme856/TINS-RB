using UnityEngine;

namespace TINS.Campaign
{
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
    public sealed class AnimatedEnemyCorpse : MonoBehaviour
    {
        public void Launch(Rigidbody2D source, Vector2 hitMomentum)
        {
            var body = GetComponent<Rigidbody2D>();
            body.linearVelocity = source.linearVelocity + hitMomentum / body.mass;
        }

        // Animation event after the final visible frame.
        public void FinishDeath() => Destroy(gameObject);
    }
}
