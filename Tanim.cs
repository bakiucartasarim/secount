// Kullanicinin tanittigi blok adlari (cizimden bagimsiz, kalici)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace SeCount
{
    public static class Tanimlar
    {
        public const string Armatur = "Armatür", Kitli = "Kendinden kitli", Kit = "Kit", Ek = "Ek", Yok = "Sayma";

        public static string Yol = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SeCount", "tanimlar.txt");
        static Dictionary<string, string> liste;

        static Dictionary<string, string> Liste
        {
            get
            {
                if (liste != null) return liste;
                var l = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(Yol))
                    foreach (var s in File.ReadAllLines(Yol, Encoding.UTF8))
                    {
                        int i = s.IndexOf('\t');
                        if (i > 0 && new[] { Armatur, Kitli, Kit, Ek, Yok }.Contains(s.Substring(0, i)))
                            l[s.Substring(i + 1)] = s.Substring(0, i);
                    }
                return liste = l;
            }
        }

        // --- Blok olmayan kit isaretleri: yazi ve cizgi/sekil ---
        public const string YaziOn = "YAZI: ", SekilOn = "ŞEKİL: ";

        public static bool Isaret(string ad) { return ad.StartsWith(YaziOn, StringComparison.Ordinal) || ad.StartsWith(SekilOn, StringComparison.Ordinal); }

        public static List<string> Isaretler { get { return Liste.Keys.Where(Isaret).ToList(); } }

        public static string YaziAd(string metin)
        {
            return YaziOn + string.Join(" ", Motor.Sade(metin).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

        // tip|renk|uzunluk|katman (katmanda | olabilir, o yuzden sonda)
        public static string SekilAd(string tip, int renk, double uzunluk, string katman)
        {
            return SekilOn + tip + "|" + renk + "|" + uzunluk.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + katman;
        }

        // Ayni tip, renk, katman ve %1 icinde ayni uzunluk
        public static string SekilBul(IEnumerable<string> isaretler, string tip, int renk, double uzunluk, string katman)
        {
            foreach (var ad in isaretler)
            {
                if (!ad.StartsWith(SekilOn, StringComparison.Ordinal)) continue;
                var p = ad.Substring(SekilOn.Length).Split(new[] { '|' }, 4);
                double u;
                if (p.Length == 4 && p[0] == tip && p[1] == renk.ToString() &&
                    string.Equals(p[3], katman, StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out u) &&
                    Math.Abs(u - uzunluk) <= Math.Max(u * 0.01, 0.01)) return ad;
            }
            return null;
        }

        static string Kural(string ad)
        {
            if (Isaret(ad)) return Yok;
            var t = Motor.TurKural(ad);
            return t == Tur.Armatur ? Armatur : t == Tur.Kit ? Kit : t == Tur.Ek ? Ek : Yok;
        }

        // Tanim varsa o, yoksa ad kurali
        public static string Bul(string ad)
        {
            string s;
            return Liste.TryGetValue(ad, out s) ? s : Kural(ad);
        }

        // Yalniz kuraldan farkli secimler saklanir
        public static void Ayarla(IEnumerable<KeyValuePair<string, string>> secimler)
        {
            foreach (var s in secimler)
                if (s.Value == Kural(s.Key)) Liste.Remove(s.Key);
                else Liste[s.Key] = s.Value;
            Directory.CreateDirectory(Path.GetDirectoryName(Yol));
            File.WriteAllLines(Yol, Liste.OrderBy(t => t.Key, StringComparer.Ordinal)
                                         .Select(t => t.Value + "\t" + t.Key), Encoding.UTF8);
        }

        public static void Sifirla() { liste = null; }
    }

    public class BlokSatir
    {
        public string Ad { get; set; }
        public int? Bolgede { get; set; }     // bolge yoksa bos
        public int Adet { get; set; }         // butun Model
        public string Secim { get; set; }
    }

    public class BlokPencere
    {
        public Window Pencere;
        public List<BlokSatir> Satirlar;
        public bool Kaydedildi;

        // bolgede: null ise bolge yok; sayilan bloklarda panelle ayni (mukerrer dusulmus)
        public BlokPencere(Dictionary<string, int> adetler, Dictionary<string, int> bolgede)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Bloklar.xaml"))
                Pencere = (Window)XamlReader.Load(s);
            Satirlar = adetler.Select(a => new BlokSatir
                              {
                                  Ad = a.Key, Adet = a.Value, Secim = Tanimlar.Bul(a.Key),
                                  Bolgede = bolgede == null ? (int?)null : bolgede.ContainsKey(a.Key) ? bolgede[a.Key] : 0
                              })
                              .OrderBy(a => a.Secim == Tanimlar.Yok).ThenByDescending(a => a.Bolgede).ThenByDescending(a => a.Adet)
                              .ThenBy(a => a.Ad, StringComparer.Ordinal).ToList();
            ((DataGrid)Pencere.FindName("Liste")).ItemsSource = Satirlar;
            ((Button)Pencere.FindName("Kaydet")).Click += (o, e) => { Kaydedildi = true; Pencere.Close(); };
            ((Button)Pencere.FindName("Vazgec")).Click += (o, e) => Pencere.Close();
        }

        public void Uygula()
        {
            Tanimlar.Ayarla(Satirlar.Select(s => new KeyValuePair<string, string>(s.Ad, s.Secim)));
        }
    }
}
