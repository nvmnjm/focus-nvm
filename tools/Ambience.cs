using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

// focus.nvm ambience generator: 15 seamless background-sound loops, all synthesized.
// PowerShell:  Add-Type -Path .\tools\Ambience.cs; [FN.Amb]::RunAll("<app folder>\audio")
// Rules of thumb used throughout: no bare sine "plinks" (they read as chimes), every layer is
// level-matched by RMS, and every loop is crossfaded into itself so the seam is inaudible.
namespace FN {
  public class BQ {
    double b0, b1, b2, a1, a2, z1, z2;
    void Norm(double bb0, double bb1, double bb2, double aa0, double aa1, double aa2) { b0 = bb0 / aa0; b1 = bb1 / aa0; b2 = bb2 / aa0; a1 = aa1 / aa0; a2 = aa2 / aa0; }
    public static BQ LowPass(double fs, double f, double q) { BQ b = new BQ(); b.SetLowPass(fs, f, q); return b; }
    public static BQ HighPass(double fs, double f, double q) { BQ b = new BQ(); double w = 2 * Math.PI * f / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q); b.Norm((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al); return b; }
    public static BQ BandPass(double fs, double f, double q) { BQ b = new BQ(); b.SetBandPass(fs, f, q); return b; }
    public static BQ Peak(double fs, double f, double q, double dB) { BQ b = new BQ(); double A = Math.Pow(10, dB / 40); double w = 2 * Math.PI * f / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q); b.Norm(1 + al * A, -2 * c, 1 - al * A, 1 + al / A, -2 * c, 1 - al / A); return b; }
    public void SetLowPass(double fs, double f, double q) { double w = 2 * Math.PI * Math.Min(f, fs * 0.45) / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q); Norm((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al); }
    public void SetBandPass(double fs, double f, double q) { double w = 2 * Math.PI * Math.Min(f, fs * 0.45) / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q); Norm(al, 0, -al, 1 + al, -2 * c, 1 - al); }
    public double Process(double x) { double y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; return y; }
  }

  public class Pink {
    double b0, b1, b2, b3, b4, b5, b6;
    public double Process(double w) {
      b0 = 0.99886 * b0 + w * 0.0555179; b1 = 0.99332 * b1 + w * 0.0750759; b2 = 0.96900 * b2 + w * 0.1538520;
      b3 = 0.86650 * b3 + w * 0.3104856; b4 = 0.55000 * b4 + w * 0.5329522; b5 = -0.7616 * b5 - w * 0.0168980;
      double p = b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362; b6 = w * 0.115926; return p * 0.11;
    }
  }

  public class Brown { double y; public double Process(double w) { y = 0.995 * y + w * 0.03; return y; } }

  // One-pole lowpass whose cutoff can move every sample (for sweeps and slow modulators).
  public class OnePole {
    double y, fs; public OnePole(double fs) { this.fs = fs; }
    public double Process(double x, double fc) { double a = 1 - Math.Exp(-2 * Math.PI * fc / fs); y += a * (x - y); return y; }
  }

  public class Gen {
    public int fs, L, F, N; public double[] Lc, Rc; public Random rng;
    public Gen(int fs, double loopSec, double fadeSec, int seed) {
      this.fs = fs; L = (int)(loopSec * fs); F = (int)(fadeSec * fs); N = L + F; Lc = new double[N]; Rc = new double[N]; rng = new Random(seed);
    }
    public double Gauss() { double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
    public double U(double lo, double hi) { return lo + (hi - lo) * rng.NextDouble(); }
    public double LogU(double lo, double hi) { return lo * Math.Pow(hi / lo, rng.NextDouble()); }
    public double[] NewBuf() { return new double[N]; }
    public double T(int i) { return (double)i / fs; }

    // Slow random modulator: lowpassed gaussian noise, unit RMS.
    public double[] Mod(double hz) {
      double[] m = new double[N]; OnePole p1 = new OnePole(fs), p2 = new OnePole(fs);
      for (int i = 0; i < N; i++) m[i] = p2.Process(p1.Process(Gauss(), hz), hz);
      ScaleToRms(m, 1.0); return m;
    }
    public static double Rms(double[] a) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * a[i]; return Math.Sqrt(s / a.Length); }
    public static void ScaleToRms(double[] a, double target) { double r = Rms(a); if (r < 1e-12) return; double k = target / r; for (int i = 0; i < a.Length; i++) a[i] *= k; }
    public static void ScaleToRms(double[] a, double[] b, double target) { double r = (Rms(a) + Rms(b)) / 2; if (r < 1e-12) return; double k = target / r; for (int i = 0; i < a.Length; i++) { a[i] *= k; b[i] *= k; } }
    public void Add(double[] l, double[] r) { for (int i = 0; i < N; i++) { Lc[i] += l[i]; Rc[i] += r[i]; } }
    public void AddPanned(double[] mono, double pan, double gain) { double gl = Math.Cos((pan + 1) * Math.PI / 4), gr = Math.Sin((pan + 1) * Math.PI / 4); for (int i = 0; i < N; i++) { Lc[i] += mono[i] * gl * gain; Rc[i] += mono[i] * gr * gain; } }
    public static void PanInto(double[] l, double[] r, int at, double[] burst, double pan, double gain) {
      double gl = Math.Cos((pan + 1) * Math.PI / 4), gr = Math.Sin((pan + 1) * Math.PI / 4);
      for (int k = 0; k < burst.Length && at + k < l.Length; k++) { l[at + k] += burst[k] * gl * gain; r[at + k] += burst[k] * gr * gain; }
    }
    // Short noise burst through a filter with an exponential decay.
    public double[] Burst(double durSec, BQ filter, double tail) {
      int len = (int)(durSec * fs * tail); double[] b = new double[len];
      for (int k = 0; k < len; k++) { double env = Math.Exp(-k / (durSec * fs)); b[k] = filter.Process(Gauss() * env); }
      return b;
    }
    public double[] Burst(double durSec, BQ filter, double tail, double attackSec) {
      int len = (int)(durSec * fs * tail); int at = Math.Max(1, (int)(attackSec * fs)); double[] b = new double[len];
      for (int k = 0; k < len; k++) { double env = Math.Exp(-k / (durSec * fs)) * Math.Min(1.0, (double)k / at); b[k] = filter.Process(Gauss() * env); }
      return b;
    }

    public void Finish(string path, double rmsDb) {
      double[] oL = new double[L], oR = new double[L];
      for (int n = 0; n < L; n++) {
        if (n < F) { double wi = Math.Sin(Math.PI / 2 * n / F), wo = Math.Cos(Math.PI / 2 * n / F); oL[n] = Lc[n] * wi + Lc[n + L] * wo; oR[n] = Rc[n] * wi + Rc[n + L] * wo; }
        else { oL[n] = Lc[n]; oR[n] = Rc[n]; }
      }
      // remove any DC
      double mL = 0, mR = 0; for (int i = 0; i < L; i++) { mL += oL[i]; mR += oR[i]; } mL /= L; mR /= L; for (int i = 0; i < L; i++) { oL[i] -= mL; oR[i] -= mR; }
      double target = Math.Pow(10, rmsDb / 20); double r = (Rms(oL) + Rms(oR)) / 2; double k = target / Math.Max(1e-12, r);
      for (int i = 0; i < L; i++) { oL[i] *= k; oR[i] *= k; }
      double peak = 0; for (int i = 0; i < L; i++) { peak = Math.Max(peak, Math.Abs(oL[i])); peak = Math.Max(peak, Math.Abs(oR[i])); }
      if (peak > 0.95) { double kk = 0.95 / peak; for (int i = 0; i < L; i++) { oL[i] *= kk; oR[i] *= kk; } }
      WriteWav(path, oL, oR, L, fs);
      Console.WriteLine(Path.GetFileName(path).PadRight(18) + " " + fs + " Hz  " + ((double)L / fs).ToString("F0") + " s  rms=" + (20 * Math.Log10((Rms(oL) + Rms(oR)) / 2)).ToString("F1") + " dBFS  peak=" + Math.Min(peak, 0.95).ToString("F2"));
    }
    public static void WriteWav(string path, double[] l, double[] r, int n, int fs) {
      int dataBytes = n * 4;
      using (FileStream f = new FileStream(path, FileMode.Create))
      using (BinaryWriter w = new BinaryWriter(f)) {
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataBytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(fs); w.Write(fs * 4); w.Write((short)4); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dataBytes);
        for (int i = 0; i < n; i++) { w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, l[i])) * 32767)); w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, r[i])) * 32767)); }
      }
    }
  }

  public static class Amb {
    // ---- steady noises ----
    public static void Balanced(string dir) {
      Gen g = new Gen(32000, 16, 1.5, 201); Pink pc = new Pink(), pl = new Pink(), pr = new Pink();
      BQ hL = BQ.HighPass(g.fs, 40, .7), hR = BQ.HighPass(g.fs, 40, .7), lL = BQ.LowPass(g.fs, 11000, .7), lR = BQ.LowPass(g.fs, 11000, .7);
      for (int i = 0; i < g.N; i++) { double c = pc.Process(g.Gauss()), a = pl.Process(g.Gauss()), b = pr.Process(g.Gauss()); g.Lc[i] = lL.Process(hL.Process(0.7 * c + 0.5 * a)); g.Rc[i] = lR.Process(hR.Process(0.7 * c + 0.5 * b)); }
      g.Finish(Path.Combine(dir, "balanced.wav"), -27);
    }
    public static void Bright(string dir) {
      Gen g = new Gen(32000, 16, 1.5, 202);
      BQ hL = BQ.HighPass(g.fs, 250, .7), hR = BQ.HighPass(g.fs, 250, .7), pL = BQ.Peak(g.fs, 6000, .8, 2), pR = BQ.Peak(g.fs, 6000, .8, 2);
      for (int i = 0; i < g.N; i++) { double c = g.Gauss(); g.Lc[i] = pL.Process(hL.Process(0.6 * c + 0.6 * g.Gauss())); g.Rc[i] = pR.Process(hR.Process(0.6 * c + 0.6 * g.Gauss())); }
      g.Finish(Path.Combine(dir, "bright.wav"), -30);
    }
    public static void Dark(string dir) {
      Gen g = new Gen(16000, 16, 1.5, 203); Brown bc = new Brown(), bl = new Brown(), br = new Brown();
      BQ hL = BQ.HighPass(g.fs, 25, .7), hR = BQ.HighPass(g.fs, 25, .7), lL = BQ.LowPass(g.fs, 450, .7), lR = BQ.LowPass(g.fs, 450, .7);
      for (int i = 0; i < g.N; i++) { double c = bc.Process(g.Gauss()), a = bl.Process(g.Gauss()), b = br.Process(g.Gauss()); g.Lc[i] = lL.Process(hL.Process(0.7 * c + 0.5 * a)); g.Rc[i] = lR.Process(hR.Process(0.7 * c + 0.5 * b)); }
      g.Finish(Path.Combine(dir, "dark.wav"), -22);
    }
    public static void Steam(string dir) {
      Gen g = new Gen(32000, 16, 1.5, 204); double[] m = g.Mod(0.7); Brown bl = new Brown(), br = new Brown();
      BQ hL = BQ.HighPass(g.fs, 1800, .7), hR = BQ.HighPass(g.fs, 1800, .7), lL = BQ.LowPass(g.fs, 7500, .7), lR = BQ.LowPass(g.fs, 7500, .7), rL = BQ.LowPass(g.fs, 140, .7), rR = BQ.LowPass(g.fs, 140, .7);
      double[] hl = g.NewBuf(), hr = g.NewBuf(), rl = g.NewBuf(), rr = g.NewBuf();
      for (int i = 0; i < g.N; i++) {
        double t = g.T(i); double gain = (1 + 0.15 * m[i]) * (1 + 0.2 * Math.Sin(2 * Math.PI * t / 8));
        hl[i] = lL.Process(hL.Process(g.Gauss())) * gain; hr[i] = lR.Process(hR.Process(g.Gauss())) * gain;
        rl[i] = rL.Process(bl.Process(g.Gauss())); rr[i] = rR.Process(br.Process(g.Gauss()));
      }
      Gen.ScaleToRms(hl, hr, 0.1); Gen.ScaleToRms(rl, rr, 0.03); g.Add(hl, hr); g.Add(rl, rr);
      g.Finish(Path.Combine(dir, "steam.wav"), -28);
    }

    // ---- water ----
    public static void Ocean(string dir) {
      Gen g = new Gen(24000, 36, 2.0, 205); int fs = g.fs;
      double[] times = { 1.6 + g.U(-0.5, 0.5), 12.6 + g.U(-0.6, 0.6), 24.0 + g.U(-0.6, 0.6) };
      double[] strength = { g.U(0.8, 1.05), g.U(0.85, 1.1), g.U(0.75, 1.0) }; double[] pans = { -0.35, 0.3, -0.1 };
      double[] wl = g.NewBuf(), wr = g.NewBuf();
      for (int w = 0; w < times.Length; w++) {
        OnePole f1 = new OnePole(fs), f2 = new OnePole(fs); double gl = Math.Cos((pans[w] + 1) * Math.PI / 4), gr = Math.Sin((pans[w] + 1) * Math.PI / 4);
        for (int i = 0; i < g.N; i++) {
          double dt = g.T(i) - times[w]; if (dt < -3 || dt > 8) continue;
          double e; if (dt < 0) { double u = (dt + 3) / 3; e = 0.55 * u * u; } else if (dt < 0.9) e = 0.55 + 0.45 * Math.Sin(Math.PI * dt / 0.9); else e = 0.55 * Math.Exp(-(dt - 0.9) / 2.4);
          e *= strength[w];
          double bright = Math.Exp(-(dt - 0.35) * (dt - 0.35) / (2 * 0.55 * 0.55)); double fc = 350 + 3200 * bright * strength[w];
          double x = f2.Process(f1.Process(g.Gauss(), fc), fc) * e;
          wl[i] += x * gl; wr[i] += x * gr;
        }
      }
      double[] bl = g.NewBuf(), br = g.NewBuf(); Pink pc = new Pink(), pl = new Pink(), pr = new Pink(); double[] m = g.Mod(0.08);
      BQ lL = BQ.LowPass(fs, 600, .7), lR = BQ.LowPass(fs, 600, .7);
      for (int i = 0; i < g.N; i++) { double c = pc.Process(g.Gauss()); double gain = 1 + 0.25 * m[i]; bl[i] = lL.Process(0.7 * c + 0.5 * pl.Process(g.Gauss())) * gain; br[i] = lR.Process(0.7 * c + 0.5 * pr.Process(g.Gauss())) * gain; }
      Gen.ScaleToRms(wl, wr, 0.1); Gen.ScaleToRms(bl, br, 0.035); g.Add(wl, wr); g.Add(bl, br);
      g.Finish(Path.Combine(dir, "ocean.wav"), -26);
    }
    public static void Stream(string dir) {
      Gen g = new Gen(32000, 24, 1.5, 206); int fs = g.fs;
      double[] mA = g.Mod(18), mA2 = g.Mod(18), mB = g.Mod(6), mB2 = g.Mod(6);
      BQ aHL = BQ.HighPass(fs, 900, .7), aHR = BQ.HighPass(fs, 900, .7), aLL = BQ.LowPass(fs, 5500, .7), aLR = BQ.LowPass(fs, 5500, .7);
      BQ bL = BQ.BandPass(fs, 450, 1.2), bR = BQ.BandPass(fs, 450, 1.2);
      double[] al = g.NewBuf(), ar = g.NewBuf(), gl = g.NewBuf(), gr = g.NewBuf(), ul = g.NewBuf(), ur = g.NewBuf();
      for (int i = 0; i < g.N; i++) {
        double c = g.Gauss();
        al[i] = aLL.Process(aHL.Process(0.6 * c + 0.6 * g.Gauss())) * Math.Max(0.05, 1 + 0.5 * (0.6 * mA[i] + 0.4 * mA2[i]));
        ar[i] = aLR.Process(aHR.Process(0.6 * c + 0.6 * g.Gauss())) * Math.Max(0.05, 1 + 0.5 * (0.6 * mA2[i] + 0.4 * mA[i]));
        gl[i] = bL.Process(g.Gauss()) * Math.Max(0.05, 1 + 0.7 * mB[i]); gr[i] = bR.Process(g.Gauss()) * Math.Max(0.05, 1 + 0.7 * mB2[i]);
      }
      // bubbles: resonant filter swept upward, excited by a 3 ms noise tick
      int maxLen = (int)(0.06 * fs);
      for (int i = 0; i < g.N - maxLen; i++) {
        if (g.rng.NextDouble() < 6.0 / fs) {
          double f0 = g.LogU(500, 2200), dur = g.U(0.03, 0.055); int len = (int)(dur * fs); double amp = g.LogU(0.2, 1.0); BQ bp = new BQ(); double[] b = new double[len]; int exc = (int)(0.003 * fs);
          for (int k = 0; k < len; k++) { bp.SetBandPass(fs, f0 * (1 + 0.35 * k / len), 9); double x = k < exc ? g.Gauss() : 0; b[k] = bp.Process(x) * Math.Exp(-3.0 * k / len) * amp; }
          Gen.PanInto(ul, ur, i, b, g.U(-0.8, 0.8), 1.0);
        }
      }
      Gen.ScaleToRms(al, ar, 0.1); Gen.ScaleToRms(gl, gr, 0.045); Gen.ScaleToRms(ul, ur, 0.03);
      g.Add(al, ar); g.Add(gl, gr); g.Add(ul, ur);
      g.Finish(Path.Combine(dir, "stream.wav"), -26);
    }
    public static void Roof(string dir) {
      Gen g = new Gen(32000, 24, 1.5, 207); int fs = g.fs;
      Pink pc = new Pink(), pl = new Pink(), pr = new Pink(); double[] m = g.Mod(0.15);
      BQ lL = BQ.LowPass(fs, 3200, .6), lR = BQ.LowPass(fs, 3200, .6), hL = BQ.HighPass(fs, 120, .7), hR = BQ.HighPass(fs, 120, .7);
      double[] hl = g.NewBuf(), hr = g.NewBuf(), il = g.NewBuf(), ir = g.NewBuf(), tl = g.NewBuf(), tr = g.NewBuf();
      BQ tbL = BQ.BandPass(fs, 1800, 2), tbR = BQ.BandPass(fs, 1800, 2); double[] mt = g.Mod(9), mt2 = g.Mod(9);
      for (int i = 0; i < g.N; i++) {
        double c = pc.Process(g.Gauss()); double gain = 1 + 0.15 * m[i];
        hl[i] = hL.Process(lL.Process(0.6 * c + 0.55 * pl.Process(g.Gauss()))) * gain; hr[i] = hR.Process(lR.Process(0.6 * c + 0.55 * pr.Process(g.Gauss()))) * gain;
        tl[i] = tbL.Process(g.Gauss()) * Math.Max(0, 1 + 0.8 * mt[i]); tr[i] = tbR.Process(g.Gauss()) * Math.Max(0, 1 + 0.8 * mt2[i]);
      }
      int maxLen = (int)(0.2 * fs);
      for (int i = 0; i < g.N - maxLen; i++) {
        double t = g.T(i); double rate = 28 * (1 + 0.3 * m[i]);
        if (g.rng.NextDouble() < rate / fs) { double[] b = g.Burst(g.LogU(0.006, 0.02), BQ.LowPass(fs, g.LogU(500, 1400), .9), 5); Gen.PanInto(il, ir, i, b, g.U(-0.9, 0.9), g.LogU(0.15, 1.0)); }
        if (g.rng.NextDouble() < 1.5 / fs) { double[] b = g.Burst(0.03, BQ.LowPass(fs, 400, .8), 5); Gen.PanInto(il, ir, i, b, g.U(-0.9, 0.9), g.U(0.5, 0.9)); }
      }
      Gen.ScaleToRms(hl, hr, 0.07); Gen.ScaleToRms(il, ir, 0.075); Gen.ScaleToRms(tl, tr, 0.02);
      g.Add(hl, hr); g.Add(il, ir); g.Add(tl, tr);
      g.Finish(Path.Combine(dir, "roof.wav"), -24);
    }

    // ---- night ----
    static void Cricket(Gen g, double[] l, double[] r, double f, double pan, double level, bool triller, double period, double seedPhase) {
      int fs = g.fs; double[] mono = g.NewBuf(); BQ lp = BQ.LowPass(fs, 7000, .7); double ph = 0;
      double pulseRate = g.U(26, 38); double pulseLen = 0.012; int pulsesPerChirp = (int)g.U(3, 6);
      // schedule pulses
      List<double> starts = new List<double>();
      if (triller) {
        double t = seedPhase; while (t < (double)g.N / fs) { double burstLen = g.U(0.8, 2.2); double pause = g.U(0.4, 1.4); double tt = t; while (tt < t + burstLen) { starts.Add(tt); tt += 1.0 / pulseRate; } t += burstLen + pause; }
      } else {
        double t = seedPhase; while (t < (double)g.N / fs) { for (int p = 0; p < pulsesPerChirp; p++) starts.Add(t + p / pulseRate); t += period * g.U(0.9, 1.1); }
      }
      foreach (double s in starts) {
        int at = (int)(s * fs); int len = (int)(pulseLen * fs); if (at < 0 || at + len >= g.N) continue;
        for (int k = 0; k < len; k++) { double env = 0.5 - 0.5 * Math.Cos(2 * Math.PI * k / len); double t = g.T(at + k); double ff = f * (1 + 0.004 * Math.Sin(2 * Math.PI * 7 * t)); ph += 2 * Math.PI * ff / fs; mono[at + k] += Math.Sin(ph) * env; }
      }
      for (int i = 0; i < g.N; i++) mono[i] = lp.Process(mono[i]);
      double gl = Math.Cos((pan + 1) * Math.PI / 4), gr = Math.Sin((pan + 1) * Math.PI / 4);
      for (int i = 0; i < g.N; i++) { l[i] += mono[i] * gl * level; r[i] += mono[i] * gr * level; }
    }
    public static void Night(string dir) {
      Gen g = new Gen(24000, 24, 1.5, 208); int fs = g.fs;
      double[] cl = g.NewBuf(), cr = g.NewBuf();
      Cricket(g, cl, cr, 4300, -0.7, 0.9, false, 0.62, 0.1);
      Cricket(g, cl, cr, 4650, -0.15, 0.55, true, 0, 0.6);
      Cricket(g, cl, cr, 4900, 0.4, 0.7, false, 0.81, 0.35);
      Cricket(g, cl, cr, 5150, 0.8, 0.4, false, 1.05, 0.9);
      double[] wl = g.NewBuf(), wr = g.NewBuf(); Brown bl = new Brown(), br = new Brown(); double[] m = g.Mod(0.15);
      BQ lL = BQ.LowPass(fs, 250, .7), lR = BQ.LowPass(fs, 250, .7), hL = BQ.HighPass(fs, 30, .7), hR = BQ.HighPass(fs, 30, .7);
      for (int i = 0; i < g.N; i++) { double gain = Math.Max(0.1, 1 + 0.5 * m[i]); wl[i] = hL.Process(lL.Process(bl.Process(g.Gauss()))) * gain; wr[i] = hR.Process(lR.Process(br.Process(g.Gauss()))) * gain; }
      Gen.ScaleToRms(cl, cr, 0.05); Gen.ScaleToRms(wl, wr, 0.04); g.Add(cl, cr); g.Add(wl, wr);
      g.Finish(Path.Combine(dir, "night.wav"), -30);
    }
    public static void QuietNight(string dir) {
      Gen g = new Gen(16000, 24, 1.5, 209); int fs = g.fs;
      double[] wl = g.NewBuf(), wr = g.NewBuf(); Brown bl = new Brown(), br = new Brown(); double[] m = g.Mod(0.12);
      BQ lL = BQ.LowPass(fs, 180, .7), lR = BQ.LowPass(fs, 180, .7), hL = BQ.HighPass(fs, 25, .7), hR = BQ.HighPass(fs, 25, .7);
      double[] al = g.NewBuf(), ar = g.NewBuf(); Pink pl = new Pink(), pr = new Pink(); BQ aL = BQ.LowPass(fs, 700, .7), aR = BQ.LowPass(fs, 700, .7);
      for (int i = 0; i < g.N; i++) {
        double gain = Math.Max(0.15, 1 + 0.6 * m[i]);
        wl[i] = hL.Process(lL.Process(bl.Process(g.Gauss()))) * gain; wr[i] = hR.Process(lR.Process(br.Process(g.Gauss()))) * gain;
        al[i] = aL.Process(pl.Process(g.Gauss())); ar[i] = aR.Process(pr.Process(g.Gauss()));
      }
      double[] cl = g.NewBuf(), cr = g.NewBuf(); Cricket(g, cl, cr, 4400, 0.5, 1.0, false, 1.6, 0.4);
      Gen.ScaleToRms(wl, wr, 0.08); Gen.ScaleToRms(al, ar, 0.02); Gen.ScaleToRms(cl, cr, 0.012);
      g.Add(wl, wr); g.Add(al, ar); g.Add(cl, cr);
      g.Finish(Path.Combine(dir, "quiet-night.wav"), -36);
    }

    // ---- fire ----
    public static void Fire(string dir) {
      Gen g = new Gen(32000, 24, 1.5, 210); int fs = g.fs;
      double[] m1 = g.Mod(3), m2 = g.Mod(1.2); Brown bl = new Brown(), br = new Brown(); Pink pl = new Pink(), pr = new Pink();
      BQ rhL = BQ.HighPass(fs, 30, .7), rhR = BQ.HighPass(fs, 30, .7), rlL = BQ.LowPass(fs, 220, .7), rlR = BQ.LowPass(fs, 220, .7);
      BQ wL = BQ.BandPass(fs, 700, .8), wR = BQ.BandPass(fs, 700, .8);
      double[] rl = g.NewBuf(), rr = g.NewBuf(), wl = g.NewBuf(), wr = g.NewBuf(), cl = g.NewBuf(), cr = g.NewBuf();
      for (int i = 0; i < g.N; i++) {
        double flick = Math.Max(0.2, 1 + 0.45 * m1[i]); double whoosh = Math.Max(0.1, 0.6 + 0.5 * m2[i]);
        rl[i] = rhL.Process(rlL.Process(bl.Process(g.Gauss()))) * flick; rr[i] = rhR.Process(rlR.Process(br.Process(g.Gauss()))) * flick;
        wl[i] = wL.Process(pl.Process(g.Gauss())) * whoosh; wr[i] = wR.Process(pr.Process(g.Gauss())) * whoosh;
      }
      int maxLen = (int)(0.3 * fs);
      for (int i = 0; i < g.N - maxLen; i++) {
        if (g.rng.NextDouble() < 14.0 / fs) { double[] b = g.Burst(g.LogU(0.003, 0.018), BQ.HighPass(fs, g.LogU(1500, 5000), .7), 5); Gen.PanInto(cl, cr, i, b, g.U(-0.8, 0.8), g.LogU(0.1, 1.0)); }
        if (g.rng.NextDouble() < 0.6 / fs) {
          double pan = g.U(-0.7, 0.7); double[] b = g.Burst(g.U(0.025, 0.04), BQ.LowPass(fs, 1800, .7), 5); Gen.PanInto(cl, cr, i, b, pan, g.U(0.8, 1.4));
          double[] th = g.Burst(0.05, BQ.LowPass(fs, 150, .8), 5); Gen.PanInto(cl, cr, i, th, pan, 1.6);
        }
      }
      Gen.ScaleToRms(rl, rr, 0.08); Gen.ScaleToRms(wl, wr, 0.035); Gen.ScaleToRms(cl, cr, 0.05);
      g.Add(rl, rr); g.Add(wl, wr); g.Add(cl, cr);
      g.Finish(Path.Combine(dir, "fire.wav"), -26);
    }

    // ---- babble (cafe murmur) ----
    public static void Babble(string dir) {
      Gen g = new Gen(24000, 24, 1.5, 211); int fs = g.fs;
      // band-limited sawtooth wavetable, 24 harmonics
      int TS = 4096; double[] table = new double[TS];
      for (int i = 0; i < TS; i++) { double ph = 2 * Math.PI * i / TS; double s = 0; for (int n = 1; n <= 24; n++) s += Math.Sin(n * ph) / n; table[i] = s * (2 / Math.PI); }
      double[] vl = g.NewBuf(), vr = g.NewBuf();
      int voices = 12;
      for (int v = 0; v < voices; v++) {
        bool low = g.rng.NextDouble() < 0.5; double f0base = low ? g.U(95, 135) : g.U(165, 235);
        double dist = g.U(0.25, 1.0); double level = Math.Pow(dist, 1.5); double pan = g.U(-0.9, 0.9); double fcDist = 1200 + 2800 * dist;
        double[] mono = g.NewBuf(); BQ f1 = new BQ(), f2 = new BQ(), f3 = BQ.BandPass(fs, 2800, 5), lp = BQ.LowPass(fs, fcDist, .7);
        double t = g.U(0, 1.5); double ph = 0;
        while (t < (double)g.N / fs) {
          double phraseLen = g.U(0.8, 3.0), pause = g.U(0.6, 2.5); double tEnd = t + phraseLen; double pitch = f0base * g.U(0.95, 1.08);
          while (t < tEnd) {
            double syl = g.U(0.10, 0.26); int at = (int)(t * fs); int len = (int)(syl * fs * 0.85); if (at + len >= g.N) break;
            double F1 = g.U(280, 850), F2 = g.U(900, 2400); f1.SetBandPass(fs, F1, 5); f2.SetBandPass(fs, F2, 7);
            double p0 = pitch * g.U(0.93, 1.07), p1 = p0 * g.U(0.9, 1.05); bool voiced = g.rng.NextDouble() < 0.8;
            for (int k = 0; k < len; k++) {
              double env = 0.5 - 0.5 * Math.Cos(2 * Math.PI * k / len); double f = p0 + (p1 - p0) * k / len; ph += f / fs; if (ph >= 1) ph -= 1;
              double idx = ph * TS; int i0 = (int)idx; double fr = idx - i0; double saw = table[i0] * (1 - fr) + table[(i0 + 1) % TS] * fr;
              double exc = voiced ? saw * 0.8 + g.Gauss() * 0.25 : g.Gauss() * 0.5;
              double y = f1.Process(exc) + 0.5 * f2.Process(exc) + 0.25 * f3.Process(exc);
              mono[at + k] += y * env;
            }
            t += syl; pitch *= 0.995;
          }
          t = tEnd + pause;
        }
        for (int i = 0; i < g.N; i++) mono[i] = lp.Process(mono[i]);
        Gen.ScaleToRms(mono, 0.05 * level);
        double gl = Math.Cos((pan + 1) * Math.PI / 4), gr = Math.Sin((pan + 1) * Math.PI / 4);
        for (int i = 0; i < g.N; i++) { vl[i] += mono[i] * gl; vr[i] += mono[i] * gr; }
      }
      // a touch of room: short feedback delay and a final lowpass
      int d = (int)(0.023 * fs); double[] rl = g.NewBuf(), rr = g.NewBuf();
      for (int i = 0; i < g.N; i++) { rl[i] = vl[i] + (i >= d ? 0.3 * rl[i - d] : 0); rr[i] = vr[i] + (i >= d + 7 ? 0.3 * rr[i - d - 7] : 0); }
      BQ oL = BQ.LowPass(fs, 3800, .7), oR = BQ.LowPass(fs, 3800, .7); for (int i = 0; i < g.N; i++) { rl[i] = oL.Process(rl[i]); rr[i] = oR.Process(rr[i]); }
      double[] fl = g.NewBuf(), fr2 = g.NewBuf(); Pink pl = new Pink(), pr = new Pink(); BQ flL = BQ.LowPass(fs, 500, .7), flR = BQ.LowPass(fs, 500, .7);
      for (int i = 0; i < g.N; i++) { fl[i] = flL.Process(pl.Process(g.Gauss())); fr2[i] = flR.Process(pr.Process(g.Gauss())); }
      Gen.ScaleToRms(rl, rr, 0.1); Gen.ScaleToRms(fl, fr2, 0.012); g.Add(rl, rr); g.Add(fl, fr2);
      g.Finish(Path.Combine(dir, "babble.wav"), -27);
    }

    // ---- transport ----
    public static void Airplane(string dir) {
      Gen g = new Gen(16000, 16, 1.5, 212); int fs = g.fs; double[] m = g.Mod(0.5); Brown bl = new Brown(), br = new Brown(); Pink pl = new Pink(), pr = new Pink();
      BQ rhL = BQ.HighPass(fs, 20, .7), rhR = BQ.HighPass(fs, 20, .7), rlL = BQ.LowPass(fs, 350, .7), rlR = BQ.LowPass(fs, 350, .7), aL = BQ.LowPass(fs, 1800, .7), aR = BQ.LowPass(fs, 1800, .7), hL = BQ.LowPass(fs, 300, .7), hR = BQ.LowPass(fs, 300, .7);
      double[] rl = g.NewBuf(), rr = g.NewBuf(), al = g.NewBuf(), ar = g.NewBuf(), hl = g.NewBuf(), hr = g.NewBuf();
      for (int i = 0; i < g.N; i++) {
        double t = g.T(i); double gain = 1 + 0.08 * m[i];
        rl[i] = rhL.Process(rlL.Process(bl.Process(g.Gauss()))) * gain; rr[i] = rhR.Process(rlR.Process(br.Process(g.Gauss()))) * gain;
        al[i] = aL.Process(pl.Process(g.Gauss())); ar[i] = aR.Process(pr.Process(g.Gauss()));
        double hum = Math.Sin(2 * Math.PI * 92 * t) + 0.5 * Math.Sin(2 * Math.PI * 184 * t) + 0.7 * Math.Sin(2 * Math.PI * 94.5 * t);
        hl[i] = hL.Process(hum); hr[i] = hR.Process(hum * 0.9 + 0.1 * Math.Sin(2 * Math.PI * 93 * t));
      }
      Gen.ScaleToRms(rl, rr, 0.08); Gen.ScaleToRms(al, ar, 0.035); Gen.ScaleToRms(hl, hr, 0.02);
      g.Add(rl, rr); g.Add(al, ar); g.Add(hl, hr);
      g.Finish(Path.Combine(dir, "airplane.wav"), -24);
    }
    public static void Boat(string dir) {
      Gen g = new Gen(16000, 24, 1.5, 213); int fs = g.fs; Brown bl = new Brown(), br = new Brown(); Pink pl = new Pink(), pr = new Pink(); double[] m = g.Mod(0.4);
      BQ eL = BQ.LowPass(fs, 110, .8), eR = BQ.LowPass(fs, 110, .8), tL = BQ.LowPass(fs, 220, .7), tR = BQ.LowPass(fs, 220, .7);
      BQ wHL = BQ.HighPass(fs, 150, .7), wHR = BQ.HighPass(fs, 150, .7), wLL = BQ.LowPass(fs, 900, .7), wLR = BQ.LowPass(fs, 900, .7);
      double[] el = g.NewBuf(), er = g.NewBuf(), wl = g.NewBuf(), wr = g.NewBuf(), ll = g.NewBuf(), lr = g.NewBuf();
      double rate = 3.2;
      for (int i = 0; i < g.N; i++) {
        double t = g.T(i); double s = Math.Max(0, Math.Sin(2 * Math.PI * rate * t)); double pulse = 0.35 + 0.65 * s * s;
        double tone = Math.Sin(2 * Math.PI * 46 * t) + 0.4 * Math.Sin(2 * Math.PI * 92 * t);
        el[i] = (eL.Process(bl.Process(g.Gauss())) * 3 + tL.Process(tone) * 0.5) * pulse; er[i] = (eR.Process(br.Process(g.Gauss())) * 3 + tR.Process(tone) * 0.5) * pulse;
        double swell = Math.Max(0.2, 1 + 0.6 * m[i]);
        wl[i] = wLL.Process(wHL.Process(pl.Process(g.Gauss()))) * swell; wr[i] = wLR.Process(wHR.Process(pr.Process(g.Gauss()))) * swell;
      }
      int maxLen = (int)(0.5 * fs);
      for (int i = 0; i < g.N - maxLen; i++) {
        if (g.rng.NextDouble() < 0.8 / fs) {
          double dur = g.U(0.15, 0.35); int len = (int)(dur * fs); double[] b = new double[len]; BQ lp = BQ.LowPass(fs, 700, .7);
          for (int k = 0; k < len; k++) { double env = 0.5 - 0.5 * Math.Cos(2 * Math.PI * k / len); b[k] = lp.Process(g.Gauss()) * env; }
          Gen.PanInto(ll, lr, i, b, g.U(-0.9, 0.9), g.LogU(0.3, 1.0));
        }
      }
      Gen.ScaleToRms(el, er, 0.08); Gen.ScaleToRms(wl, wr, 0.045); Gen.ScaleToRms(ll, lr, 0.02);
      g.Add(el, er); g.Add(wl, wr); g.Add(ll, lr);
      g.Finish(Path.Combine(dir, "boat.wav"), -24);
    }
    public static void Bus(string dir) {
      Gen g = new Gen(16000, 24, 1.5, 214); int fs = g.fs; Brown bl = new Brown(), br = new Brown(); Pink pl = new Pink(), pr = new Pink();
      double[] m1 = g.Mod(4), m2 = g.Mod(0.6), m3 = g.Mod(0.3);
      BQ iL = BQ.LowPass(fs, 260, .8), iR = BQ.LowPass(fs, 260, .8), rL = BQ.LowPass(fs, 300, .7), rR = BQ.LowPass(fs, 300, .7), tL = BQ.BandPass(fs, 900, .7), tR = BQ.BandPass(fs, 900, .7);
      double[] il = g.NewBuf(), ir = g.NewBuf(), rl = g.NewBuf(), rr = g.NewBuf(), tl = g.NewBuf(), tr = g.NewBuf(), kl = g.NewBuf(), kr = g.NewBuf();
      double ph = 0;
      for (int i = 0; i < g.N; i++) {
        double f = 34 * (1 + 0.01 * m3[i]); ph += 2 * Math.PI * f / fs; double idle = 0;
        for (int n = 1; n <= 6; n++) idle += Math.Sin(n * ph) / n;
        idle *= Math.Max(0.3, 1 + 0.15 * m1[i]);
        il[i] = iL.Process(idle); ir[i] = iR.Process(idle * 0.95 + 0.05 * g.Gauss());
        double road = Math.Max(0.3, 1 + 0.1 * m2[i]); rl[i] = rL.Process(bl.Process(g.Gauss())) * road; rr[i] = rR.Process(br.Process(g.Gauss())) * road;
        tl[i] = tL.Process(pl.Process(g.Gauss())); tr[i] = tR.Process(pr.Process(g.Gauss()));
      }
      int maxLen = (int)(0.1 * fs);
      for (int i = 0; i < g.N - maxLen; i++) {
        if (g.rng.NextDouble() < 0.4 / fs) {
          double dur = g.U(0.02, 0.06); int len = (int)(dur * fs); double[] b = new double[len]; BQ hp = BQ.HighPass(fs, 2500, .7);
          for (int k = 0; k < len; k++) { double env = Math.Exp(-3.0 * k / len) * (0.6 + 0.4 * Math.Sin(2 * Math.PI * 40 * k / fs)); b[k] = hp.Process(g.Gauss()) * env; }
          Gen.PanInto(kl, kr, i, b, g.U(-0.8, 0.8), g.LogU(0.2, 0.8));
        }
      }
      Gen.ScaleToRms(il, ir, 0.06); Gen.ScaleToRms(rl, rr, 0.07); Gen.ScaleToRms(tl, tr, 0.02); Gen.ScaleToRms(kl, kr, 0.008);
      g.Add(il, ir); g.Add(rl, rr); g.Add(tl, tr); g.Add(kl, kr);
      for (int i = 0; i < g.N; i++) { double sway = 1 + 0.06 * Math.Sin(2 * Math.PI * g.T(i) / 6); g.Lc[i] *= sway; g.Rc[i] *= sway; }
      g.Finish(Path.Combine(dir, "bus.wav"), -24);
    }
    public static void Train(string dir) {
      double loop = 24; Gen g = new Gen(24000, loop, 1.5, 215); int fs = g.fs; Brown bl = new Brown(), br = new Brown(); Pink pl = new Pink(), pr = new Pink(); double[] m = g.Mod(0.8);
      BQ rL = BQ.LowPass(fs, 180, .7), rR = BQ.LowPass(fs, 180, .7), hL = BQ.BandPass(fs, 1500, .6), hR = BQ.BandPass(fs, 1500, .6);
      double[] rl = g.NewBuf(), rr = g.NewBuf(), hl = g.NewBuf(), hr = g.NewBuf(), cl = g.NewBuf(), cr = g.NewBuf();
      for (int i = 0; i < g.N; i++) {
        double gain = Math.Max(0.3, 1 + 0.12 * m[i]);
        rl[i] = rL.Process(bl.Process(g.Gauss())) * gain; rr[i] = rR.Process(br.Process(g.Gauss())) * gain;
        hl[i] = hL.Process(pl.Process(g.Gauss())); hr[i] = hR.Process(pr.Process(g.Gauss()));
      }
      int joints = 33; double P = loop / joints; // exact division keeps the rhythm seamless across the loop seam
      for (int j = 0; j < joints + 2; j++) {
        double tj = j * P + 0.1; double pan = (j % 2 == 0) ? -0.3 : 0.3;
        for (int h = 0; h < 2; h++) {
          int at = (int)((tj + h * 0.14) * fs); if (at >= g.N) continue;
          double amp = (h == 0 ? 1.0 : 0.8) * g.U(0.9, 1.1);
          double[] body = g.Burst(0.035, BQ.LowPass(fs, 500, .8), 5); Gen.PanInto(cl, cr, at, body, pan, amp);
          double[] click = g.Burst(0.006, BQ.HighPass(fs, 2500, .7), 5); Gen.PanInto(cl, cr, at, click, pan, amp * 0.4);
        }
      }
      Gen.ScaleToRms(rl, rr, 0.08); Gen.ScaleToRms(hl, hr, 0.02); Gen.ScaleToRms(cl, cr, 0.05);
      g.Add(rl, rr); g.Add(hl, hr); g.Add(cl, cr);
      g.Finish(Path.Combine(dir, "train.wav"), -25);
    }

    public static void RunAll(string dir) {
      Directory.CreateDirectory(dir);
      Balanced(dir); Bright(dir); Dark(dir); Ocean(dir); Stream(dir); Night(dir); Fire(dir); Babble(dir);
      Steam(dir); Airplane(dir); Boat(dir); Bus(dir); Train(dir); Roof(dir); QuietNight(dir);
    }
  }
}
