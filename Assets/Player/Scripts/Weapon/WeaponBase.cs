using UnityEngine;

public abstract class WeaponBase : MonoBehaviour
{
    public bool isAttacking { get; protected set; }
    public float targetFPS = 60f;

    protected PlayerStats stats;
    protected PlayerControl playerControl;

    public virtual void Initialize(PlayerStats playerStats, PlayerControl control)
    {
        stats = playerStats;
        playerControl = control;
    }

    public abstract void ExecuteBasicAttack();
    public virtual void ReleaseBasicAttack() { }
    public abstract void ExecuteSpecialAttack();
    public virtual void OnUnequip() { isAttacking = false; }
}