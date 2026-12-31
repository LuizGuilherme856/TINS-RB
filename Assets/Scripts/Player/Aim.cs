using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class Aim : MonoBehaviour
{
    [SerializeField] private PlayerInputHandler playerInput;
    [SerializeField] private float angleThreshold = 70f; //Angle threshold between facing right and facing up.
   // [SerializeField] private float flipSpriteAngleOffset = 20f; //Require crossing this threshold before changing the current aiming direction.
    [SerializeField] private PlayerAnimation playerAnimation;

    [SerializeField] private bool showDebug= false;

    //Events used to update weapon sprite sorting.
    public event Action onAimingNorthAction, onNotAimingNorthAction;

    

    private void Update()
    {
        float angle = playerInput.GetAimAngle();
        if (showDebug) Aux.Print(angle.ToString(), true);
        ApplyAngle(angle);
    }

    internal void ApplyAngle(float angle)
    {
        bool right = angle > -90f && angle <= 90f;
        playerAnimation.SetFlipSprite(right ? 1 : -1);
        transform.rotation = Quaternion.Euler(0, 0, right ? angle : 180f + angle);
    }

    internal float ShipShotAngle(Vector3 muzzle, float original)
    {
        if (playerInput.UsesSeatInput || playerInput.isUsingController || playerInput.HasAutomaticTarget) return original;
        var camera = Camera.main;
        if (!camera) return original;
        Vector3 cursor = Input.mousePosition;
        cursor.z = camera.WorldToScreenPoint(muzzle).z;
        Vector2 delta = camera.ScreenToWorldPoint(cursor) - muzzle;
        Vector2 forward = Quaternion.Euler(0, 0, original) * Vector3.right;
        return Vector2.Dot(delta, forward) > .1f ? Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg : original;
    }

    public bool GetIsAimingRight()
    {
        var angle = playerInput.GetAimAngle();
        if (angle > -90 && angle <= 90)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public float GetAimAngle()
    {
        return playerInput.GetAimAngle();
    }

    
    public Direction AimDirection()
    {
        var angle = playerInput.GetAimAngle();
        if(angle > - angleThreshold && angle < angleThreshold)
        {
            Aux.Print("East", showDebug);
            onNotAimingNorthAction?.Invoke();
            return Direction.East;   
        }
        else if(angle >= angleThreshold && angle <= 110)
        {
            Aux.Print("North", showDebug);
            onAimingNorthAction?.Invoke();

            return Direction.North;
        }
        else if (angle <= -angleThreshold && angle >= -110)
        {
            Aux.Print("South", showDebug);
            onNotAimingNorthAction?.Invoke();
            return Direction.South;
        }
        else
        {
            Aux.Print("West", showDebug);
            onNotAimingNorthAction?.Invoke();
            return Direction.West;
        }
    }


    public Transform GetAimTransform()
    {
        return transform;
    }
    
}


