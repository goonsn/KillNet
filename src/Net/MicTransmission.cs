namespace Killcraft
{
    internal sealed class MicTransmission
    {
        public bool Open { get; private set; }
        private float releasedAt = -100f;

        // Drain Steam's final voice frames briefly after key-up, never across a privacy boundary.
        public bool Update(float now, bool armed, bool testing, bool typing, bool talk)
        {
            if (!armed || testing || typing)
            {
                Reset();
                return false;
            }
            if (Open && !talk)
            {
                releasedAt = now;
            }
            Open = talk;
            return Open || now - releasedAt < 0.3f;
        }

        public void Reset()
        {
            Open = false;
            releasedAt = -100f;
        }
    }
}
