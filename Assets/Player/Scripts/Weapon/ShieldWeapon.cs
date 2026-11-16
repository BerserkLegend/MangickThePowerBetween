using System.Collections;
using UnityEngine;

public class ShieldWeapon : WeaponBase
{
    [SerializeField] private Animator anim;

    [Header("Block / Parry (Deflect)")]
    [SerializeField] private float baseParryFrames = 12f;
    [SerializeField] private float antiSpamResetDelay = 1.2f;
    private int consecutiveParries = 0;
    private float lastParryInputTime;

    public bool isDeflecting { get; private set; }
    public bool isBlocking { get; private set; }
    private bool isHoldingButton = false;
    private Coroutine deflectCoroutine;

    [Header("Step Attack (Special)")]
    [SerializeField] private float stepFrames = 10f;
    [SerializeField] private float stepSpeed = 12f;
    [SerializeField] private float attackActiveFrames = 5f;
    [SerializeField] private float recoveryFrames = 10f;
    [SerializeField] private float baseHeavyDamage = 15f;
    [SerializeField] private float baseKnockdownDamage = 25f;
    [SerializeField] private float damageBonusPer3Rage = 0.15f;
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRange = 1.6f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Rage Bar")]
    public int currentRage = 0;
    public int maxRage = 15;
    [SerializeField] private float rageDecayInterval = 2.5f;
    private float rageDecayTimer = 0f;

    [Header("Heavy Parry Tokens")]
    [SerializeField] private float heavyTokenResetTime = 1.75f;
    private int usedHeavyTokens = 0;
    private bool heavyTokenLocked = false;
    private float heavyTokenResetTimer = 0f;

    private Rigidbody2D rb;

    void Start()
    {
        if (anim == null) anim = GetComponentInParent<Animator>();
        if (playerControl == null) playerControl = GetComponentInParent<PlayerControl>();
        if (playerControl != null) rb = playerControl.GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (currentRage > 0)
        {
            rageDecayTimer += Time.deltaTime;
            if (rageDecayTimer >= rageDecayInterval)
            {
                rageDecayTimer = 0f;
                currentRage = Mathf.Max(0, currentRage - 1);
                ClampHeavyTokens();
            }
        }

        if (!isHoldingButton && consecutiveParries > 0 && Time.time > lastParryInputTime + antiSpamResetDelay)
        {
            consecutiveParries = 0;
        }

        if (heavyTokenLocked)
        {
            if (!isDeflecting && !isBlocking)
            {
                heavyTokenResetTimer += Time.deltaTime;
                if (heavyTokenResetTimer >= heavyTokenResetTime)
                {
                    heavyTokenLocked = false;
                    usedHeavyTokens = 0;
                    heavyTokenResetTimer = 0f;
                }
            }
            else
            {
                heavyTokenResetTimer = 0f;
            }
        }
    }

    public override void ExecuteBasicAttack()
    {
        if (isAttacking) return;

        isHoldingButton = true;
        lastParryInputTime = Time.time;

        if (playerControl != null)
        {
            playerControl.FaceCursor();
        }

        if (deflectCoroutine != null)
        {
            StopCoroutine(deflectCoroutine);
        }
        deflectCoroutine = StartCoroutine(DeflectAndBlockRoutine());
    }

    public override void ReleaseBasicAttack()
    {
        isHoldingButton = false;
        isBlocking = false;
        isDeflecting = false;

        if (deflectCoroutine != null)
        {
            StopCoroutine(deflectCoroutine);
            deflectCoroutine = null;
        }

        if (anim != null) anim.SetBool("IsBlocking", false);
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        ReleaseBasicAttack();
        if (playerControl != null) playerControl.isMovementLocked = false;
    }

    private IEnumerator DeflectAndBlockRoutine()
    {
        float activeParryFrames = Mathf.Max(1f, baseParryFrames - consecutiveParries);

        isDeflecting = true;
        isBlocking = false;

        if (anim != null)
        {
            anim.SetTrigger("Deflect");
            anim.SetBool("IsBlocking", true);
        }

        yield return new WaitForSeconds(activeParryFrames / targetFPS);

        isDeflecting = false;

        if (isHoldingButton)
        {
            isBlocking = true;
        }
        else if (anim != null)
        {
            anim.SetBool("IsBlocking", false);
        }
    }

    public bool TryDefend(Vector2 attackerPosition, int hpDamage, float balanceDamage, bool isHeavyAttack)
    {
        if (!isDeflecting && !isBlocking) return false;

        if (playerControl != null && attackerPosition != Vector2.zero)
        {
            float facingDir = Mathf.Sign(playerControl.transform.localScale.x);
            float attackDir = Mathf.Sign(attackerPosition.x - playerControl.transform.position.x);
            if (facingDir != attackDir)
            {
                return false;
            }
        }

        if (isDeflecting)
        {
            if (!isHeavyAttack)
            {
                RegisterSuccessfulParry();
                return true;
            }
            else
            {
                int maxTokens = currentRage / 5;
                int availableTokens = maxTokens - usedHeavyTokens;

                if (!heavyTokenLocked && availableTokens > 0)
                {
                    usedHeavyTokens++;
                    heavyTokenLocked = true;
                    heavyTokenResetTimer = 0f;

                    RegisterSuccessfulParry();
                    Debug.Log("<color=cyan>Парирован тяжёлый удар токеном ярости!</color>");
                    return true;
                }

                return false;
            }
        }

        if (isBlocking)
        {
            if (isHeavyAttack)
            {
                return false;
            }

            if (stats != null)
            {
                stats.ApplyBalanceDamageOnly(balanceDamage);
            }
            return true;
        }

        return false;
    }

    private void RegisterSuccessfulParry()
    {
        isDeflecting = false;
        consecutiveParries++;
        lastParryInputTime = Time.time;

        currentRage = Mathf.Min(maxRage, currentRage + 1);
        Debug.Log($"<color=yellow>Дефлект! Ярость: {currentRage}/{maxRage}</color>");
    }

    public override void ExecuteSpecialAttack()
    {
        if (isAttacking) return;

        ReleaseBasicAttack();
        StartCoroutine(StepAttackRoutine());
    }

    private IEnumerator StepAttackRoutine()
    {
        isAttacking = true;
        if (playerControl != null)
        {
            playerControl.FaceCursor();
            playerControl.isMovementLocked = true;
        }

        if (anim != null) anim.SetTrigger("StepAttack");

        float facingDir = playerControl != null ? Mathf.Sign(playerControl.transform.localScale.x) : 1f;
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(facingDir * stepSpeed, rb.linearVelocity.y);
        }

        yield return new WaitForSeconds(stepFrames / targetFPS);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        int rageTiers = currentRage / 3;
        float multiplier = 1f + (rageTiers * damageBonusPer3Rage);

        float finalHeavyDamage = baseHeavyDamage * multiplier;
        float finalKnockdownDamage = baseKnockdownDamage * multiplier;

        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPoint.position, attackRange, enemyLayer);
        if (hitEnemies.Length > 0)
        {
            rageDecayTimer = 0f;
        }

        foreach (Collider2D enemy in hitEnemies)
        {
            enemy.GetComponent<EnemyStats>()?.TakeDamage(finalHeavyDamage, finalKnockdownDamage);
        }

        yield return new WaitForSeconds(attackActiveFrames / targetFPS);
        yield return new WaitForSeconds(recoveryFrames / targetFPS);

        if (playerControl != null) playerControl.isMovementLocked = false;
        isAttacking = false;
    }

    public void OnPlayerTookHealthDamage()
    {
        currentRage = Mathf.Max(0, currentRage - 5);
        ClampHeavyTokens();

        heavyTokenResetTimer = 0f;
    }

    private void ClampHeavyTokens()
    {
        int maxTokens = currentRage / 5;
        if (usedHeavyTokens > maxTokens)
        {
            usedHeavyTokens = maxTokens;
        }
    }
}