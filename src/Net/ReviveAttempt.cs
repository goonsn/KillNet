namespace Killcraft
{
    // One rescuer's progress for one downed teammate. Completion and credit are separate
    // because another rescuer or a checkpoint may have brought the teammate back first.
    internal sealed class ReviveAttempt
    {
        public readonly int Death;
        private float elapsed;
        private bool sent, credited;

        public ReviveAttempt(int death) => Death = death;

        public void Interrupt() => elapsed = 0f;

        public bool Advance(float delta, float needed, out float progress)
        {
            progress = 0f;
            if (sent)
            {
                return false;
            }
            elapsed += delta;
            sent = elapsed >= needed;
            progress = sent ? 1f : elapsed / needed;
            return true;
        }

        public bool Confirm(int death)
        {
            if (!sent || credited || death != Death)
            {
                return false;
            }
            credited = true;
            return true;
        }
    }
}
