// CAD'den bagimsiz hesap motoru
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace KesifPanel
{
    public enum Tur { Yok, Armatur, Kit, Ek }

    public class Oge
    {
        public string Ad; public Tur Tur; public double X, Y; public object Id;
    }

    public class Bolge
    {
        public string Ad { get; set; }
        public int Adet { get; set; }
        public string Renk { get; set; }
        public List<double[]> Koseler = new List<double[]>();
        public List<Oge> Icerik = new List<Oge>();
    }

    public class Satir
    {
        public string Poz { get; set; }
        public int Toplam { get; set; }
        public string Temel;     // kitsiz/kitli satirlarini birlestiren ad
        public bool Kitli;
        public bool Bilgi;       // Excel KESIF sayfasina girmez
        public int[] Bolgeler;
        public List<Oge> Ogeler = new List<Oge>();
    }

    public class Sonuc
    {
        public List<Satir> Satirlar = new List<Satir>();
        public List<Oge> Supheli = new List<Oge>();
        public Dictionary<Oge, Oge> Kitler = new Dictionary<Oge, Oge>();   // armatur -> kiti
        public int Disarida, Cakisan;
    }

    public static class Motor
    {
        public static double Mesafe = 150.0;   // kit-armatur en fazla merkez uzakligi
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const string SensorNet = "VARLIK SENSÖRÜ (L2 KİTLİ HARİÇ)";
        const string SensorHam = "VARLIK SENSÖRÜ (ÇİZİMDEKİ)";

        static string Sade(string s)
        {
            return s.ToUpper(Tr).Replace('İ', 'I').Replace('Ö', 'O').Replace('Ü', 'U')
                    .Replace('Ş', 'S').Replace('Ç', 'C').Replace('Ğ', 'G').Trim();
        }

        public static Tur TurBul(string ad)
        {
            var s = Sade(ad);
            if (s.Contains("ACIL AYD") && s.Contains("KIT")) return Tur.Kit;
            if (Regex.IsMatch(s, @"^(L\d+|.Z\d{2})")) return Tur.Armatur;
            if (s.StartsWith("VARLIK SENS") || s.StartsWith("(E) TAKS")) return Tur.Ek;
            return Tur.Yok;
        }

        static bool Sensor(string ad) { return Sade(ad).StartsWith("VARLIK SENS"); }
        static bool L2(string ad) { return Regex.IsMatch(Sade(ad), @"^L2(\D|$)"); }

        public static bool Icinde(double x, double y, List<double[]> k)
        {
            bool c = false;
            for (int i = 0, j = k.Count - 1; i < k.Count; j = i++)
                if ((k[i][1] > y) != (k[j][1] > y) &&
                    x < (k[j][0] - k[i][0]) * (y - k[i][1]) / (k[j][1] - k[i][1]) + k[i][0])
                    c = !c;
            return c;
        }

        // Once en yakin cift: bir kit yalnizca bir armature baglanir
        static HashSet<Oge> KitBagla(List<Oge> icerik, Sonuc s)
        {
            var arm = icerik.Where(o => o.Tur == Tur.Armatur).OrderBy(o => o.X).ToList();
            var xs = arm.Select(o => o.X).ToArray();
            var ciftler = new List<Tuple<double, Oge, Oge>>();
            var kitler = icerik.Where(o => o.Tur == Tur.Kit).ToList();
            foreach (var k in kitler)
            {
                int i = Array.BinarySearch(xs, k.X - Mesafe);
                if (i < 0) i = ~i;
                else while (i > 0 && xs[i - 1] >= k.X - Mesafe) i--;
                for (; i < arm.Count && xs[i] <= k.X + Mesafe; i++)
                {
                    double dx = arm[i].X - k.X, dy = arm[i].Y - k.Y, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d <= Mesafe) ciftler.Add(Tuple.Create(d, k, arm[i]));
                }
            }
            var kitli = new HashSet<Oge>();
            var bagli = new HashSet<Oge>();
            foreach (var c in ciftler.OrderBy(c => c.Item1))
                if (!bagli.Contains(c.Item2) && !kitli.Contains(c.Item3))
                { bagli.Add(c.Item2); kitli.Add(c.Item3); s.Kitler[c.Item3] = c.Item2; }
            s.Supheli.AddRange(kitler.Where(k => !bagli.Contains(k)));
            return kitli;
        }

        public static Sonuc Hesapla(List<Oge> ogeler, List<Bolge> bolgeler)
        {
            var s = new Sonuc();
            var tablo = new Dictionary<string, Satir>();
            int n = bolgeler.Count;
            Func<string, string, bool, bool, Satir> al = (poz, temel, kitli, bilgi) =>
            {
                Satir r;
                if (!tablo.TryGetValue(poz, out r))
                    tablo[poz] = r = new Satir { Poz = poz, Temel = temel, Kitli = kitli, Bilgi = bilgi, Bolgeler = new int[n] };
                return r;
            };
            var sayac = new Dictionary<Oge, int>();
            for (int b = 0; b < n; b++)
            {
                var bo = bolgeler[b];
                bo.Icerik = ogeler.Where(o => Icinde(o.X, o.Y, bo.Koseler)).ToList();
                bo.Adet = bo.Icerik.Count(o => o.Tur == Tur.Armatur);
                foreach (var o in bo.Icerik) { int v; sayac.TryGetValue(o, out v); sayac[o] = v + 1; }
                var kitli = KitBagla(bo.Icerik, s);
                int sen = 0, l2 = 0;
                foreach (var o in bo.Icerik)
                {
                    if (o.Tur == Tur.Kit) continue;
                    Satir r;
                    if (o.Tur == Tur.Ek && Sensor(o.Ad)) { sen++; r = al(SensorHam, SensorHam, false, true); }
                    else if (kitli.Contains(o))
                    {
                        bool l = L2(o.Ad);
                        if (l) l2++;
                        r = al(o.Ad + (l ? " SENSÖRLÜ KİTLİ" : " KİTLİ"), o.Ad, true, false);
                    }
                    else r = al(o.Ad, o.Ad, false, false);
                    r.Bolgeler[b]++;
                    r.Ogeler.Add(o);
                }
                if (sen > 0) al(SensorNet, SensorNet, false, false).Bolgeler[b] = sen - l2;
            }
            foreach (var r in tablo.Values) r.Toplam = r.Bolgeler.Sum();
            s.Satirlar = tablo.Values.OrderBy(r => No(r.Temel)).ThenBy(r => r.Temel, StringComparer.Ordinal)
                              .ThenBy(r => r.Kitli).ToList();
            s.Disarida = ogeler.Count(o => !sayac.ContainsKey(o));
            s.Cakisan = sayac.Count(x => x.Value > 1);
            return s;
        }

        // Supheli kit + yakinindaki urunler (menzilde yoksa en yakin urun) + o urunlerin kitleri
        public static List<Oge> SupheliGrup(Oge kit, List<Oge> ogeler, Sonuc s)
        {
            Func<Oge, double> uzak = o => Math.Sqrt((o.X - kit.X) * (o.X - kit.X) + (o.Y - kit.Y) * (o.Y - kit.Y));
            var arm = ogeler.Where(o => o.Tur == Tur.Armatur).ToList();
            var yakin = arm.Where(o => uzak(o) <= Mesafe).ToList();
            if (yakin.Count == 0) yakin = arm.OrderBy(uzak).Take(1).ToList();
            var l = new List<Oge> { kit };
            foreach (var a in yakin)
            {
                l.Add(a);
                Oge q;
                if (s.Kitler.TryGetValue(a, out q) && !l.Contains(q)) l.Add(q);
            }
            return l;
        }

        static int No(string p)
        {
            var m = Regex.Match(p, @"^L(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 1000;
        }
    }
}
