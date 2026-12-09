using System;
namespace OptiBep.Tests
{
    public static class FrameRateSamplerTests
    {
        public static void Run()
        {
            FrameRateSampler sampler = new FrameRateSampler();
            sampler.Update(100, 10);
            Require(!sampler.HasSample, "First update must establish a baseline, not display an invented rate.");
            sampler.Update(130, 11);
            Require(Math.Abs(sampler.FramesPerSecond - 30) < 0.01, "30 rendered frames over one real second must report 30 FPS.");
            sampler.Update(130, 11);
            Require(Math.Abs(sampler.FramesPerSecond - 30) < 0.01, "Duplicate host callbacks must not count extra frames.");
            sampler.Update(190, 11.5);
            Require(Math.Abs(sampler.FramesPerSecond - 120) < 0.01, "Sampling must use frame count and real time independently of game time scale.");
            sampler.Update(191, 11.51);
            Require(Math.Abs(sampler.FramesPerSecond - 120) < 0.01, "The displayed rate must remain stable between half-second samples.");
            sampler.Update(1, 0);
            Require(!sampler.HasSample, "A frame/time reset must clear the old sample.");
            sampler.Update(61, 1);
            Require(Math.Abs(sampler.FramesPerSecond - 60) < 0.01, "Sampling must recover after a clock/frame reset.");
            Console.WriteLine("PASS: real-time FPS sampling, duplicate callbacks, stable display and reset recovery.");
        }
        private static void Require(bool condition, string message)
        { if (!condition) throw new Exception("FAIL: " + message); }
    }
}
