using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Turns a collision into damage on the car the player is driving.
    ///
    /// <para><b>Deliberately almost empty.</b> Every rule it applies lives in
    /// <see cref="CarRepair"/> as a pure function, because nothing in a batch run can drive a
    /// car into a wall: what the gate can check is the rule, and what is left here is reading
    /// a collision and handing it over. The same split
    /// <see cref="RaceHandlingFeedback.IsSlide"/> already uses, and the reason the repair bill
    /// is reachable at all rather than being a page nobody's car ever earns - which is the
    /// shape of defect this queue has found five times.</para>
    ///
    /// <para>The hardest contact in the collision decides, not the first: hitting a corner
    /// registers several contact points at once and billing the player for the gentlest of
    /// them would read as a car that bounces off walls for nothing.</para>
    ///
    /// <para>Added by <see cref="DripKingsMenuController"/> wherever it adds
    /// <see cref="RaceHandlingFeedback"/>, so every course damages a car rather than only the
    /// one somebody remembered to wire up.</para>
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaceCollisionDamage : MonoBehaviour
    {
        /// <summary>
        /// Condition taken off by the last impact that marked the car, for a HUD or a test to
        /// read. Nought until something hits hard enough.
        /// </summary>
        public int LastImpactDamage { get; private set; }

        private void OnCollisionEnter(Collision collision)
        {
            // Not while the player is in a menu: a car left resting against a wall with the
            // tablet open is not crashing, and a scene settling as it loads is not either.
            if (!DripKingsMenuController.IsGameplayActive) return;

            float speed = collision.relativeVelocity.magnitude;
            float squarest = 1f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                float upDot = Mathf.Abs(Vector3.Dot(collision.GetContact(i).normal, Vector3.up));
                if (upDot < squarest) squarest = upDot;
            }

            LastImpactDamage = CarRepair.RecordImpact(speed, squarest);
        }
    }
}
