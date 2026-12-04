using UnityEngine;

// A town bench one fake player at a time sits on (FakePlayer reserves it). The scene builder sets which way the sitter
// looks: a bench seen from the front faces the camera (back), one seen end-on faces east or west (the side sit frames).
public class Bench : MonoBehaviour
{
    const float SeatForward = 0.15f; // the sitter sits just south of the bench sprite, so it draws in front of it

    public Vector3 facing = Vector3.back;

    public Vector3 Seat => transform.position + Vector3.back * SeatForward;
}
