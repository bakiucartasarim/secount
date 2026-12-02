using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Markup;

namespace SeCount
{
    public class Durum
    {
        public List<Oge> Ogeler;
        public List<Bolge> Bolgeler = new List<Bolge>();
        public Sonuc Sonuc = new Sonuc();
        public int Gizli, Bozuk, SupheliSira;
        public void Hesapla()
        {
            Sonuc = Motor.Hesapla(Ogeler ?? new List<Oge>(), Bolgeler);
            SupheliSira = 0;
        }
    }

    public class PozSatir
    {
        public string Poz { get; set; }
        public int Kitsiz { get; set; }
        public int Kitli { get; set; }
        public int Toplam { get; set; }
        public List<Oge> Ogeler;
    }

    public class Panel
    {
        public static readonly string[] Renkler = { "#E53935", "#FDD835", "#43A047", "#00ACC1", "#1E88E5", "#D81B60" };
        public UserControl Gorunum;
        public Durum Durum = new Durum();
        public event Action<string> Komut;
        readonly DataGrid bolgeler, pozlar;

        T Bul<T>(string ad) where T : class { return Gorunum.FindName(ad) as T; }

        public Panel()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                Gorunum = (UserControl)XamlReader.Load(s);
            bolgeler = Bul<DataGrid>("Bolgeler");
            pozlar = Bul<DataGrid>("Pozlar");
            foreach (var ad in new[] { "Ekle", "Cokgen", "Sil", "Cerceve", "Yenile", "ExcelB", "Goster", "SupheliB", "HS", "HSE" })
            {
                var k = ad;
                Bul<Button>(ad).Click += (o, e) =>
                {
                    bolgeler.CommitEdit(DataGridEditingUnit.Row, true);
                    if (Komut != null) Komut(k);
                };
            }
        }

        public Bolge SeciliBolge { get { return bolgeler.SelectedItem as Bolge; } }
        public PozSatir SeciliPoz { get { return pozlar.SelectedItem as PozSatir; } }

        public void Goster(string cizim)
        {
            if (cizim != null) Bul<TextBlock>("Cizim").Text = cizim;
            var s = Durum.Sonuc;
            for (int i = 0; i < Durum.Bolgeler.Count; i++) Durum.Bolgeler[i].Renk = Renkler[i % Renkler.Length];
            bolgeler.ItemsSource = Durum.Bolgeler.ToList();
            pozlar.ItemsSource = s.Satirlar.Where(t => !t.Bilgi).GroupBy(t => t.Temel).Select(g => new PozSatir
            {
                Poz = g.Key,
                Kitsiz = g.Where(t => !t.Kitli).Sum(t => t.Toplam),
                Kitli = g.Where(t => t.Kitli).Sum(t => t.Toplam),
                Toplam = g.Sum(t => t.Toplam),
                Ogeler = g.SelectMany(t => t.Ogeler).ToList()
            }).ToList();
            var arm = s.Satirlar.Where(t => Motor.TurBul(t.Temel) == Tur.Armatur).ToList();
            Bul<TextBlock>("KToplam").Text = arm.Sum(t => t.Toplam).ToString("N0");
            Bul<TextBlock>("KKitli").Text = arm.Where(t => t.Kitli).Sum(t => t.Toplam).ToString("N0");
            Bul<TextBlock>("KSupheli").Text = s.Supheli.Count.ToString();
            var u = new List<string>();
            if (s.Cakisan > 0) u.Add("⚠ " + s.Cakisan + " blok birden fazla bölgede, çift sayıldı.");
            if (Durum.Bolgeler.Count > 0 && s.Disarida > 0) u.Add(s.Disarida + " blok bölge dışında (lejant dahil).");
            if (Durum.Gizli > 0) u.Add(Durum.Gizli + " blok kapalı/donuk katmanda, sayılmadı.");
            if (Durum.Bozuk > 0) u.Add("⚠ " + Durum.Bozuk + " bloğun sınırı okunamadı, sayılmadı.");
            Bul<TextBlock>("Uyari").Text = string.Join("\n", u);
        }
    }
}
