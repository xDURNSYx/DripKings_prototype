using UnityEngine;
using UnityEngine.InputSystem;

namespace DripKings.MVP
{
    /// <summary>Reset the offline test vehicle and race using R; independent of network gameplay.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class MvpRaceRestart : MonoBehaviour
    {
        [SerializeField] private CheckpointRace race;
        [SerializeField] private float recoveryY = -10f;
        private Rigidbody body;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        public void Configure(CheckpointRace targetRace) => race = targetRace;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void Update()
        {
            if (!DripKingsMenuController.IsGameplayActive) return;

            // The prototype course has unprotected edges. Do not strand the player below it.
            if (transform.position.y < recoveryY)
            {
                Restart();
                return;
            }

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                Restart();
        }

        public static int MilesPerHour(Vector3 velocity)
        {
            Vector3 levelVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
            return Mathf.RoundToInt(levelVelocity.magnitude * 2.23693629f);
        }

        private void OnGUI()
        {
            if (!DripKingsMenuController.IsGameplayActive || body == null) return;
            int mph = MilesPerHour(body.linearVelocity);
            Rect panel = new Rect(Screen.width - 224, Screen.height - 135, 204, 110);
            GUI.Box(panel, "");
            var numberStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 39,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            numberStyle.normal.textColor = new Color32(244, 171, 58, 255);
            GUI.Label(new Rect(panel.x + 8, panel.y + 4, 188, 58), mph.ToString() + " MPH", numberStyle);
            var captionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            captionStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.x + 8, panel.y + 66, 188, 34),
                "R - RESTART  |  AUTO RECOVER", captionStyle);
        }

        public void Restart()
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            Physics.SyncTransforms();
            body.Sleep();
            if (race != null) race.ResetRace();
        }
    }
}
