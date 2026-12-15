/* global console */

const finalTargets = [1, 0.9, 0.8, 0.7, 0.6, 0.5];
const earlySpeeds = [0.8, 0.8, 0.8, 0.8, 0.8, 0.8];
const phaseShift = [0, 0, 0, 0, 0, 0];

for (let t = 0; t <= 1; t += 0.1) {
  const orderBlend = t < 0.55 ? t * 0.3 : Math.pow((t - 0.55) / 0.45, 1.5) * 0.7 + 0.3 * 0.55;
  const earlyProgress = earlySpeeds[0] * t + Math.sin(t * 6 + phaseShift[0]) * 0.04 * (1 - t);
  const finalProgress = finalTargets[0] * (1 - Math.pow(1 - t, 3));
  const blended = earlyProgress * (1 - orderBlend) + finalProgress * orderBlend;
  console.log("t=" + t.toFixed(2) + " orderBlend=" + orderBlend.toFixed(2) + " blended=" + blended.toFixed(2) + " earlyProgress=" + earlyProgress.toFixed(2) + " finalProgress=" + finalProgress.toFixed(2));
}
