namespace OptiBep
{
    public sealed class FrameRateSampler
    {
        private bool initialized;
        private int startFrame, lastFrame;
        private double startTime, lastTime;
        public bool HasSample { get; private set; }
        public double FramesPerSecond { get; private set; }

        public void Update(int frame, double realtime)
        {
            if (!initialized || frame < lastFrame || realtime < lastTime)
            {
                initialized = true;
                HasSample = false;
                FramesPerSecond = 0;
                startFrame = lastFrame = frame;
                startTime = lastTime = realtime;
                return;
            }
            if (frame == lastFrame) return;
            lastFrame = frame;
            lastTime = realtime;
            double elapsed = realtime - startTime;
            if (elapsed < 0.5) return;
            FramesPerSecond = (frame - startFrame) / elapsed;
            HasSample = true;
            startFrame = frame;
            startTime = realtime;
        }
    }
}
