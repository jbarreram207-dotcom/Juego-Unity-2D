using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;


public class DetectionZone : MonoBehaviour
{
    public UnityEvent noCollidersRemain;

    public List<Collider2D> detectedColliders = new List<Collider2D>();

    [SerializeField] private bool detectsPlayer = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (detectsPlayer)
        {
            if (collision.CompareTag(PlayerController.Tag))
            {
                detectedColliders.Add(collision);
            }
        }
        else
        {
            detectedColliders.Add(collision);

        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        detectedColliders.Remove(collision);

        if (detectedColliders.Count <= 0)
        {
            noCollidersRemain.Invoke();
        }
    }

}
