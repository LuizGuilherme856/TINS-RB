using UnityEngine;

/// <summary>Checks only the segment covered by the weapon, once per volley.</summary>
public class CheckIfEnemiesAreTooClose : MonoBehaviour
{
    private readonly RaycastHit2D[] hits = new RaycastHit2D[8];
    private ContactFilter2D filter;

    private void Awake()
    {
        filter.SetLayerMask(LayerMask.GetMask("Enemy/DefaultEnemy", "GhostEnemy", "Enemy/CantTouchEnemies"));
        filter.useTriggers = true;
    }

    public bool TryGetContact(Vector3 player, Vector3 muzzle, out Vector3 origin)
    {
        int count = Physics2D.Linecast(player, muzzle, filter, hits);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            // A collider overlapping the player can be returned at distance zero even behind them.
            if (hit.fraction == 0f && Vector2.Dot(hit.collider.bounds.center - player, muzzle - player) < 0f)
                continue;

            origin = Vector3.Lerp(player, muzzle, hit.fraction);
            return true;
        }

        origin = muzzle;
        return false;
    }
}
