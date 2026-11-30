using UnityEngine;
using System.Collections;
using UnityEngine.Rendering;

[RequireComponent(typeof(Rigidbody2D), typeof(TouchingDirections))]
[RequireComponent(typeof(Animator), typeof(Damageable))]
public class Skelly : MonoBehaviour
{
public float walkSpeed = 3f;
public float walkStopRate = 0.6f;
public DetectionZone attackZone;
public DetectionZone cliffDetectionZone;

Rigidbody2D rb;
TouchingDirections touchingDirections;
Animator animator;
Damageable damageable;


public enum WalkableDirection { Right, Left}

private WalkableDirection _walkDirection;
private Vector2 walkDirectionVector = Vector2.right;

    public WalkableDirection WalkDirection
    {
        get { return _walkDirection;}
        set {
            if(_walkDirection != value)
            {
                //Direction flipped
                gameObject.transform.localScale = new Vector2(gameObject.transform.localScale.x * -1, gameObject.transform.localScale.y);

                if(value == WalkableDirection.Right)
                {
                    walkDirectionVector = Vector2.right;
                } else if(value == WalkableDirection.Left)
                {
                    walkDirectionVector = Vector2.left;
                }
            }

             _walkDirection = value; }
    }


    public bool _hasTarget = false;
    public bool HasTarget { get {return _hasTarget;} 
    private set
        {
            _hasTarget = value;   
            animator.SetBool(AnimationStrings.hasTarget, value);    
        }
    }

    public bool CanMove
    {
        get
        {
            return animator.GetBool(AnimationStrings.canMove);
        }
    }

    public float AttackCooldown { get
        {
            return animator.GetFloat(AnimationStrings.attackCooldown);
        } private set
        {
          animator.SetFloat(AnimationStrings.attackCooldown, Mathf.Max(value, 0));  
        }}

    private void Awake()
    {
        rb=GetComponent<Rigidbody2D>();
        touchingDirections = GetComponent<TouchingDirections>();
        animator = GetComponent<Animator>();
        damageable = GetComponent<Damageable>();
    }

    void FixedUpdate()
    {

        if(touchingDirections.IsGrounded && touchingDirections.IsOnWall || cliffDetectionZone.detectedColliders.Count == 0)
        {
            FlipDirection();
        }

        if(!damageable.LockVelocity)
        {
            if(CanMove)
            rb.velocity = new Vector2(walkSpeed * walkDirectionVector.x, rb.velocity.y); 
        else
            rb.velocity = new Vector2(Mathf.Lerp(rb.velocity.x, 0, walkStopRate),rb.velocity.y);}
    }

    void Update()
    {
     HasTarget = attackZone.detectedColliders.Count > 0;   

     FlipDirectionBasedOnEnemyPosition();

     if(AttackCooldown > 0)
     {
     AttackCooldown -= Time.deltaTime;
     }
    }

    private void FlipDirection()
    {
        if(WalkDirection ==WalkableDirection.Right)
        {
            WalkDirection = WalkableDirection.Left;
        } else if (WalkDirection == WalkableDirection.Left)
        {
            WalkDirection = WalkableDirection.Right;
        } else
        {
            Debug.LogError("Current walkable direction is not set to legal values of right or left");
        }
    }

    public void OnHit(int damage, Vector2 knockback)
    {
        rb.velocity = new Vector2(knockback.x, rb.velocity.y + knockback.y);
    }

    private void FlipDirectionBasedOnEnemyPosition()
    {
        if (!HasTarget)
        {
            return;
        }

        var collision = attackZone.detectedColliders[0];
        Vector3 enemyDirection = (collision.transform.position - transform.position).normalized;
        float result = Vector3.Dot(transform.right, enemyDirection);

        if (result > 0.1f)
        {
            WalkDirection = WalkableDirection.Right;
        }
        else if (result < -0.1f)
        {
            WalkDirection = WalkableDirection.Left;
        }
    }

}
//ESTE ES EL CODIGO ORIGINAL POR SI LA CAGO