using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>Spins a landmark such as the SkyWheel without scripting the whole prop.</summary>
    public sealed class PcbSpinner : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 8f;

        public void Configure(float speed) => degreesPerSecond = speed;

        private void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
