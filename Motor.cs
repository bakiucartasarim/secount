// CAD'den bagimsiz hesap motoru
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SeCount
{
    public enum Tur { Yok, Armatur, Kit, Ek }

    public class Oge
    {
        public string Ad, Katman = ""; public Tur Tur; public double X, Y; public object Id;
        public double W, H;      // yazi/sekil isaretinin yari boyutlari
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

    public class Ayar
    {
        public bool MukerrerDus = true;      // mukerrerler sayimda 1 sayilsin
        public bool FarkliKatman = true;     // katmani farkli olsa da mukerrer sayilsin
        public double Tolerans = 1.0;        // merkezler arasi en fazla uzaklik
    }

    // Tur: MUKERRER (ilk oge kalir, digerleri fazla) / YAKIN / CAKISMA
    public class Ustuste
    {
        public string Tur;
        public List<Oge> Ogeler = new List<Oge>();
    }

    public class Sonuc
    {
        public List<Satir> Satirlar = new List<Satir>();
        public List<Oge> Supheli = new List<Oge>();
        public Dictionary<Oge, Oge> Kitler = new Dictionary<Oge, Oge>();   // armatur -> kiti
        public List<Ustuste> Ustusteler = new List<Ustuste>();
        public List<Oge> Fazlalar { get { return Ustusteler.Where(u => u.Tur == Motor.Mukerrer).SelectMany(u => u.Ogeler.Skip(1)).ToList(); } }
        public int Disarida, Cakisan, Birlesen;
    }

    public static class Motor
    {
        public static double Mesafe = 150.0;   // kit-armatur en fazla merkez uzakligi
        public const string Mukerrer = "MÜKERRER", Yakin = "YAKIN", Cakisma = "ÇAKIŞMA";
        public const double YakinSinir = 20.0, CakismaSinir = 15.0;
        public static Ayar Ayar = new Ayar();
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const string SensorNet = "VARLIK SENSÖRÜ (L2 KİTLİ HARİÇ)";
        const string SensorHam = "VARLIK SENSÖRÜ (ÇİZİMDEKİ)";

        public static string Sade(string s)
        {
            return s.ToUpper(Tr).Replace('İ', 'I').Replace('Ö', 'O').Replace('Ü', 'U')
                    .Replace('Ş', 'S').Replace('Ç', 'C').Replace('Ğ', 'G').Trim();
        }

        // Once kullanici tanimi, yoksa ad kurali
        public static Tur TurBul(string ad)
        {
            var t = Tanimlar.Bul(ad);
            return t == Tanimlar.Armatur || t == Tanimlar.Kitli ? Tur.Armatur
                 : t == Tanimlar.Kit ? Tur.Kit : t == Tanimlar.Ek ? Tur.Ek : Tur.Yok;
        }

        static bool KendindenKitli(string ad) { return Tanimlar.Bul(ad) == Tanimlar.Kitli; }

        public static Tur TurKural(string ad)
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
            var arm = icerik.Where(o => o.Tur == Tur.Armatur && !KendindenKitli(o.Ad)).OrderBy(o => o.X).ToList();
            var xs = arm.Select(o => o.X).ToArray();
            var ciftler = new List<Tuple<double, Oge, Oge>>();
            var kitler = icerik.Where(o => o.Tur == Tur.Kit && !Tanimlar.Isaret(o.Ad)).ToList();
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
            // Yazi/sekil isareti en yakin armature baglanir; o armaturde kit varsa ayni kit sayilir
            foreach (var k in icerik.Where(o => o.Tur == Tur.Kit && Tanimlar.Isaret(o.Ad)))
            {
                Oge en = null;
                double enKutu = Mesafe, enMerkez = 0;
                foreach (var o in arm)
                {
                    double dx = Math.Abs(o.X - k.X), dy = Math.Abs(o.Y - k.Y);
                    double bx = Math.Max(dx - k.W, 0), by = Math.Max(dy - k.H, 0);
                    double kutu = Math.Sqrt(bx * bx + by * by), merkez = Math.Sqrt(dx * dx + dy * dy);
                    if (kutu > Mesafe) continue;
                    if (en == null || kutu < enKutu - 1e-6 || (kutu < enKutu + 1e-6 && merkez < enMerkez))
                    { en = o; enKutu = kutu; enMerkez = merkez; }
                }
                if (en == null) s.Supheli.Add(k);
                else if (!kitli.Add(en)) s.Birlesen++;
                else s.Kitler[en] = k;
            }
            return kitli;
        }

        // Merkeze gore ust uste binenler; hicbir sey silinmez
        public static List<Ustuste> UstusteBul(List<Oge> ogeler)
        {
            double hucre = Math.Max(YakinSinir, Ayar.Tolerans);
            var izgara = new Dictionary<Tuple<long, long>, List<Oge>>();
            Func<double, long> h = v => (long)Math.Floor(v / hucre);
            Func<Oge, Oge, double> uzak = (p, q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
            var sonuc = new List<Ustuste>();
            var grup = new Dictionary<Oge, Ustuste>();
            foreach (var o in ogeler)      // izgarada yalniz kalan ogeler durur
            {
                Oge kalan = null;
                var yakinlar = new List<Oge>();
                for (long u = h(o.X) - 1; u <= h(o.X) + 1; u++)
                    for (long v = h(o.Y) - 1; v <= h(o.Y) + 1; v++)
                    {
                        List<Oge> kutu;
                        if (!izgara.TryGetValue(Tuple.Create(u, v), out kutu)) continue;
                        foreach (var q in kutu)
                        {
                            double d = uzak(o, q);
                            if (q.Ad == o.Ad)
                            {
                                if (d <= Ayar.Tolerans && (Ayar.FarkliKatman || q.Katman == o.Katman))
                                {
                                    if (kalan == null || d < uzak(o, kalan)) kalan = q;
                                }
                                else if (d <= YakinSinir) yakinlar.Add(q);
                            }
                            else if (d <= CakismaSinir && q.Tur == Tur.Armatur && o.Tur == Tur.Armatur) yakinlar.Add(q);
                        }
                    }
                if (kalan != null)
                {
                    Ustuste g;
                    if (!grup.TryGetValue(kalan, out g))
                    {
                        grup[kalan] = g = new Ustuste { Tur = Mukerrer };
                        g.Ogeler.Add(kalan);
                        sonuc.Add(g);
                    }
                    g.Ogeler.Add(o);
                    continue;
                }
                foreach (var q in yakinlar)
                {
                    var g = new Ustuste { Tur = q.Ad == o.Ad ? Yakin : Cakisma };
                    g.Ogeler.Add(q);
                    g.Ogeler.Add(o);
                    sonuc.Add(g);
                }
                var a = Tuple.Create(h(o.X), h(o.Y));
                List<Oge> l;
                if (!izgara.TryGetValue(a, out l)) izgara[a] = l = new List<Oge>();
                l.Add(o);
            }
            return sonuc.OrderBy(u => u.Tur == Mukerrer ? 0 : u.Tur == Cakisma ? 1 : 2).ToList();
        }

        public static Sonuc Hesapla(List<Oge> ogeler, List<Bolge> bolgeler)
        {
            var s = new Sonuc();
            s.Ustusteler = UstusteBul(ogeler);
            if (Ayar.MukerrerDus)
            {
                var fazla = new HashSet<Oge>(s.Fazlalar);
                ogeler = ogeler.Where(o => !fazla.Contains(o)).ToList();
            }
            // Bolge varsa yalniz bolgelerdeki ust uste binmeler gosterilir
            if (bolgeler.Count > 0)
                s.Ustusteler = s.Ustusteler.Where(u => bolgeler.Any(b => Icinde(u.Ogeler[0].X, u.Ogeler[0].Y, b.Koseler))).ToList();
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
                    else if (KendindenKitli(o.Ad)) r = al(o.Ad, o.Ad, true, false);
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
