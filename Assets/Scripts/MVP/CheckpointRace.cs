using UnityEngine;
using UnityEngine.SceneManagement;

namespace DripKings.MVP
{
    /// <summary>
    /// Offline checkpoint sequence and lap timer. Trigger gates require a collider marked Is
    /// Trigger.
    ///
    /// <para><b>What a finish pays is no longer this component's decision.</b> It used to
    /// carry a serialized <c>finishReward</c> of 50 credits and hand it over through
    /// <c>LocalGarage.AwardCredits</c> every time the last gate was crossed - undeclared to
    /// the player, unrecorded in the save, round the outside of
    /// <see cref="ClassifiedsMarket.Receive"/>, and repeatable for ever, because the R key
    /// resets the race. A finish now asks <see cref="CircuitRacing"/> whether this player
    /// holds an entry for this course today, and the purse that answers is the one printed on
    /// the sign-up card before the entry was paid. A lap with no entry behind it is practice
    /// and pays nothing, which the finish line says out loud.</para>
    /// </summary>
    public sealed class CheckpointRace : MonoBehaviour
    {
        [SerializeField] private int checkpointCount = 4;
        [SerializeField] private int lapsToFinish = 1;
        [SerializeField] private LocalGarage garage;
        [SerializeField] private bool showHud = true;

        public void Configure(LocalGarage targetGarage) => garage = targetGarage;

        /// <summary>Number of gates on a longer course, applied before the first Start.</summary>
        public void SetCheckpointCount(int count) => checkpointCount = Mathf.Clamp(count, 1, 512);

        /// <summary>Courses with their own HUD switch the stock lap readout off.</summary>
        public void SetHudVisible(bool visible) => showHud = visible;
        private int nextCheckpoint;
        private int completedLaps;
        private float startTime;
        private float finishTime;
        private bool finished;
        private int awardedCredits;

        public int NextCheckpoint => nextCheckpoint;
        public int CompletedLaps => completedLaps;
        public bool Finished => finished;
        public int AwardedCredits => awardedCredits;
        public float ElapsedSeconds => finished ? finishTime : Time.time - startTime;

        private void Start() { ResetRace(); }

        public void ResetRace()
        {
            // Serialized values can be corrupted or edited outside the Inspector.
            // Never allow a zero-gate or zero-lap race to award credits.
            checkpointCount = Mathf.Max(1, checkpointCount);
            lapsToFinish = Mathf.Max(1, lapsToFinish);
            nextCheckpoint = 0;
            completedLaps = 0;
            finished = false;
            startTime = Time.time;
            finishTime = 0f;
            awardedCredits = 0;
        }

        public void ReachCheckpoint(int index)
        {
            if (finished || index != nextCheckpoint) return;
            nextCheckpoint++;
            if (nextCheckpoint < checkpointCount) return;
            nextCheckpoint = 0;
            completedLaps++;
            if (completedLaps >= lapsToFinish)
            {
                finishTime = Time.time - startTime;
                finished = true;
                // The course that was finished, named rather than assumed: CircuitRacing pays
                // only when the open entry was taken for this course, so an entry into the
                // long coast event cannot be collected by driving the four-gate district.
                awardedCredits = CircuitRacing.Settle(SceneManager.GetActiveScene().name);
                // The garage paints the car and prints the balance; it no longer pays out.
                if (garage != null && awardedCredits > 0) garage.RefreshFromSave();
            }
        }

        private void OnGUI()
        {
            if (!showHud) return;
            if (!DripKingsMenuController.IsGameplayActive) return;
            GUI.Label(new Rect(16, 16, 640, 28), finished
                ? $"FINISH! {finishTime:F2}s | {CircuitRacing.FinishNotice(awardedCredits)}"
                : $"Lap {completedLaps + 1}/{lapsToFinish}  Gate {nextCheckpoint + 1}/{checkpointCount}  Time {ElapsedSeconds:F2}s");
            GUI.Label(new Rect(16, 42, 550, 25), "WASD / Arrows drive | SPACE emergency brake | SHIFT foot brake | R restart");
        }
    }

}
