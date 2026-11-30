
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    public Transform point1;
    public Transform point2;
    public float speed = 2f;

    private Rigidbody2D rb;
    private bool going = true;
    private Transform playerOnPlatform;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.position = point1.position;
    }

    void FixedUpdate()
    {
        Vector2 previousPosition = rb.position;

        Vector2 wantedPosition = going
            ? point2.position
            : point1.position;

        Vector2 newPosition = Vector2.MoveTowards(
            previousPosition,
            wantedPosition,
            speed * Time.fixedDeltaTime
        );

        rb.MovePosition(newPosition);

        Vector2 platformMovement = newPosition - previousPosition;

        if (playerOnPlatform != null)
        {
            Rigidbody2D playerRb = playerOnPlatform.GetComponent<Rigidbody2D>();

            if (playerRb != null)
            {
                playerRb.position += platformMovement;
            }
        }

        if (Vector2.Distance(newPosition, wantedPosition) < 0.01f)
        {
            going = !going;
        }
    }

    private void OnCollisionEnter2D(Collision2D col)
    {
        if (col.gameObject.CompareTag("Player"))
        {
            foreach (ContactPoint2D contact in col.contacts)
            {
                if (contact.normal.y < -0.5f)
                {
                    playerOnPlatform = col.transform;
                    break;
                }
            }
        }
    }

    private void OnCollisionExit2D(Collision2D col)
    {
        if (playerOnPlatform == col.transform)
        {
            playerOnPlatform = null;
        }
    }
}
