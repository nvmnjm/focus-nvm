using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// focus.nvm sound + icon generator.
// PowerShell:  Add-Type -Path .\tools\RainSynth.cs -ReferencedAssemblies System.Drawing; [RP.Synth]::Run("<app folder>")
namespace RP {
  public class Biquad {
    double b0, b1, b2, a1, a2, z1, z2;
    void Norm(double bb0, double bb1, double bb2, double aa0, double aa1, double aa2) {
      b0 = bb0 / aa0; b1 = bb1 / aa0; b2 = bb2 / aa0; a1 = aa1 / aa0; a2 = aa2 / aa0;
    }
    public static Biquad LowPass(double fs, double f, double q) {
      Biquad b = new Biquad(); double w = 2 * Math.PI * f / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
      b.Norm((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al); return b;
    }
    public static Biquad HighPass(double fs, double f, double q) {
      Biquad b = new Biquad(); double w = 2 * Math.PI * f / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
      b.Norm((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al); return b;
    }
    public static Biquad BandPass(double fs, double f, double q) {
      Biquad b = new Biquad(); double w = 2 * Math.PI * f / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
      b.Norm(al, 0, -al, 1 + al, -2 * c, 1 - al); return b;
    }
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

  public static class Synth {
    static Random rng = new Random(20260912);
    static double Gauss() { double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
    static double LogU(double lo, double hi) { return lo * Math.Pow(hi / lo, rng.NextDouble()); }
    static double Rms(double[] a, int n) { double s = 0; for (int i = 0; i < n; i++) s += a[i] * a[i]; return Math.Sqrt(s / n); }
    static void Scale(double[] a, double k) { for (int i = 0; i < a.Length; i++) a[i] *= k; }

    public static void WriteWav(string path, double[][] ch, int n, int fs) {
      short nch = (short)ch.Length; int dataBytes = n * nch * 2;
      using (FileStream f = new FileStream(path, FileMode.Create))
      using (BinaryWriter w = new BinaryWriter(f)) {
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataBytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write(nch); w.Write(fs);
        w.Write(fs * nch * 2); w.Write((short)(nch * 2)); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dataBytes);
        for (int i = 0; i < n; i++) for (int c = 0; c < nch; c++) {
          double v = ch[c][i]; if (v > 1) v = 1; if (v < -1) v = -1; w.Write((short)Math.Round(v * 32767));
        }
      }
    }

    // A raindrop is a very short burst of band-limited noise. No pure tones: tones read as bells.
    static void Drop(double[] dL, double[] dR, int at, int fs, double gain) {
      double amp = LogU(0.12, 1.0) * 0.3 * gain;
      double pan = rng.NextDouble(); double gl = Math.Cos(pan * Math.PI / 2), gr = Math.Sin(pan * Math.PI / 2);
      double dur = LogU(0.003, 0.014); int len = (int)(dur * fs * 6);
      Biquad bp = Biquad.BandPass(fs, LogU(1200, 4500), 1.8);
      for (int k = 0; k < len && at + k < dL.Length; k++) {
        double env = Math.Exp(-k / (dur * fs)); double s = bp.Process(Gauss() * env) * amp * 2.0; dL[at + k] += s * gl; dR[at + k] += s * gr;
      }
    }

    public static void Rain(string path, int fs, double loopSec, double hiss, double lp, double hp, double dropRate, double dropGain, double rumble, double modDepth, double rmsDb) {
      double fadeSec = 1.5; int L = (int)(loopSec * fs); int F = (int)(fadeSec * fs); int N = L + F;
      double[] hL = new double[N], hR = new double[N], rL = new double[N], rR = new double[N], dL = new double[N], dR = new double[N];
      Pink pc = new Pink(), pl = new Pink(), pr = new Pink();
      Biquad lpL = Biquad.LowPass(fs, lp, 0.6), lpR = Biquad.LowPass(fs, lp, 0.6), hpL = Biquad.HighPass(fs, hp, 0.7), hpR = Biquad.HighPass(fs, hp, 0.7);
      Biquad lp2L = Biquad.LowPass(fs, lp * 1.6, 0.6), lp2R = Biquad.LowPass(fs, lp * 1.6, 0.6);
      Biquad rumL = Biquad.LowPass(fs, 140, 0.8), rumR = Biquad.LowPass(fs, 140, 0.8);
      Biquad dlpL = Biquad.LowPass(fs, lp * 1.3, 0.7), dlpR = Biquad.LowPass(fs, lp * 1.3, 0.7);
      double brown = 0;
      for (int i = 0; i < N; i++) {
        double t = (double)i / fs;
        double g = 1 + modDepth * (0.6 * Math.Sin(2 * Math.PI * t / loopSec) + 0.4 * Math.Sin(2 * Math.PI * 2 * t / loopSec + 1.3));
        double c = pc.Process(Gauss()), a = pl.Process(Gauss()), b = pr.Process(Gauss());
        double xl = 0.6 * c + 0.55 * a, xr = 0.6 * c + 0.55 * b;
        xl = hpL.Process(lp2L.Process(lpL.Process(xl))); xr = hpR.Process(lp2R.Process(lpR.Process(xr)));
        hL[i] = g * xl; hR[i] = g * xr;
        brown = 0.998 * brown + Gauss() * 0.02; rL[i] = rumL.Process(brown) * g; rR[i] = rumR.Process(brown) * g;
      }
      int maxLen = (int)(0.5 * fs);
      for (int i = 0; i < N - maxLen; i++) {
        double t = (double)i / fs; double g = 1 + 0.5 * modDepth * Math.Sin(2 * Math.PI * t / loopSec);
        if (rng.NextDouble() < dropRate * g / fs) Drop(dL, dR, i, fs, dropGain);
      }
      for (int i = 0; i < N; i++) { dL[i] = dlpL.Process(dL[i]); dR[i] = dlpR.Process(dR[i]); }
      double kh = (0.10 * hiss) / Math.Max(1e-9, (Rms(hL, N) + Rms(hR, N)) / 2); Scale(hL, kh); Scale(hR, kh);
      double kr = rumble > 0 ? (0.05 * rumble) / Math.Max(1e-9, (Rms(rL, N) + Rms(rR, N)) / 2) : 0; Scale(rL, kr); Scale(rR, kr);
      double[] xL = new double[N], xR = new double[N];
      for (int i = 0; i < N; i++) { xL[i] = hL[i] + rL[i] + dL[i]; xR[i] = hR[i] + rR[i] + dR[i]; }
      double[] oL = new double[L], oR = new double[L];
      for (int n = 0; n < L; n++) {
        if (n < F) { double wi = Math.Sin(Math.PI / 2 * n / F), wo = Math.Cos(Math.PI / 2 * n / F); oL[n] = xL[n] * wi + xL[n + L] * wo; oR[n] = xR[n] * wi + xR[n + L] * wo; }
        else { oL[n] = xL[n]; oR[n] = xR[n]; }
      }
      double target = Math.Pow(10, rmsDb / 20); double k = target / Math.Max(1e-9, (Rms(oL, L) + Rms(oR, L)) / 2); Scale(oL, k); Scale(oR, k);
      double peak = 0; for (int i = 0; i < L; i++) { peak = Math.Max(peak, Math.Abs(oL[i])); peak = Math.Max(peak, Math.Abs(oR[i])); }
      if (peak > 0.97) { Scale(oL, 0.97 / peak); Scale(oR, 0.97 / peak); }
      WriteWav(path, new double[][] { oL, oR }, L, fs);
      Console.WriteLine(Path.GetFileName(path) + "  rms=" + (20 * Math.Log10((Rms(oL, L) + Rms(oR, L)) / 2)).ToString("F1") + " dBFS  peak=" + Math.Min(peak, 0.97).ToString("F2"));
    }

    static void Note(double[] buf, int fs, double start, double f0, double amp, double decay) {
      double[][] parts = new double[][] { new double[] { 1.0, 1.0, 1.0 }, new double[] { 2.0, 0.42, 0.6 }, new double[] { 3.0, 0.2, 0.4 }, new double[] { 4.2, 0.09, 0.3 }, new double[] { 5.4, 0.045, 0.22 } };
      int s = (int)(start * fs);
      foreach (double[] p in parts) {
        double d = decay * p[2]; int len = Math.Min(buf.Length - s, (int)(d * 6 * fs));
        for (int k = 0; k < len; k++) { double tt = (double)k / fs; double env = Math.Exp(-tt / d) * Math.Min(1, tt / 0.004); buf[s + k] += Math.Sin(2 * Math.PI * f0 * p[0] * tt) * p[1] * env * amp; }
      }
    }
    public static void Chime(string path, int fs, double len, double[][] notes) {
      int n = (int)(len * fs); double[] b = new double[n];
      foreach (double[] nt in notes) Note(b, fs, nt[0], nt[1], nt[2], nt[3]);
      double peak = 0; for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Abs(b[i]));
      Scale(b, 0.62 / Math.Max(1e-9, peak));
      int fo = (int)(0.15 * fs); for (int i = 0; i < fo; i++) b[n - 1 - i] *= (double)i / fo;
      WriteWav(path, new double[][] { b }, n, fs);
      Console.WriteLine(Path.GetFileName(path) + "  ok");
    }
    public static void Silence(string path) { int fs = 8000; int n = fs * 5; WriteWav(path, new double[][] { new double[n] }, n, fs); Console.WriteLine("silence.wav  ok"); }

    // Icon: black square, thin white arc with a centre dot.
    public static void Icon(string path, int size, bool maskable) {
      using (Bitmap bmp = new Bitmap(size, size))
      using (Graphics g = Graphics.FromImage(bmp)) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Black);
        float s = maskable ? size * 0.78f : size; float cx = size / 2f, cy = size / 2f;
        float r = 0.30f * s, stroke = 0.062f * s;
        using (Pen pen = new Pen(Color.White, stroke)) {
          pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
          g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, -90f, 300f);
        }
        float d = 0.065f * s;
        g.FillEllipse(Brushes.White, cx - d, cy - d, 2 * d, 2 * d);
        bmp.Save(path, ImageFormat.Png);
      }
      Console.WriteLine(Path.GetFileName(path) + "  ok");
    }

    public static void Run(string outDir) {
      string a = Path.Combine(outDir, "audio"), ic = Path.Combine(outDir, "icons");
      Directory.CreateDirectory(a); Directory.CreateDirectory(ic);
      int fs = 32000; double loop = 24;
      //   path, fs, loop, hiss, lowpass Hz, highpass Hz, drops/s, drop gain, rumble, slow modulation, loudness dBFS
      Rain(Path.Combine(a, "rain-light.wav"), fs, loop, 0.35, 3000, 300, 3, 0.7, 0.0, 0.20, -27);
      Rain(Path.Combine(a, "rain-medium.wav"), fs, loop, 0.60, 4200, 220, 9, 0.6, 0.1, 0.18, -24.5);
      Rain(Path.Combine(a, "rain-heavy.wav"), fs, loop, 1.00, 5600, 160, 24, 0.55, 0.3, 0.15, -22);
      Chime(Path.Combine(a, "chime-focus.wav"), fs, 3.4, new double[][] { new double[] { 0.0, 659.25, 0.6, 1.2 }, new double[] { 0.42, 523.25, 0.7, 1.7 } });
      Chime(Path.Combine(a, "chime-break.wav"), fs, 3.6, new double[][] { new double[] { 0.0, 523.25, 0.55, 1.0 }, new double[] { 0.38, 659.25, 0.55, 1.0 }, new double[] { 0.76, 783.99, 0.65, 1.6 } });
      Silence(Path.Combine(a, "silence.wav"));
      Icon(Path.Combine(ic, "icon-512.png"), 512, false);
      Icon(Path.Combine(ic, "icon-192.png"), 192, false);
      Icon(Path.Combine(ic, "apple-touch-icon.png"), 180, false);
      Icon(Path.Combine(ic, "maskable-512.png"), 512, true);
    }
  }
}
