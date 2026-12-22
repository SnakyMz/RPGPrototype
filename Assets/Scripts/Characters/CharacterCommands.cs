using UnityEngine;

public struct CharacterCommands
{
    public Vector2 move;     // x = side, y = forward, range -1 to 1
    public float aimYaw;     // world yaw (degrees) that move is relative to
    public float aimPitch;   // degrees, positive = looking down
    public bool faceAim;     // turn the body to aimYaw even without move input
    public bool sprint;      // held
    public bool crouchToggle; // one-frame
    public bool jump;        // one-frame
    public bool dodge;       // one-frame
}