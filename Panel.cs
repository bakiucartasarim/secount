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
        public bool Eski;      // blok tanimlari degisti, yeniden okunmali
        public int Gizli, Bozuk, SupheliSira, UstusteSira;
        public void Hesapla()
        {
            Sonuc = Motor.Hesapla(Ogeler ?? new List<Oge>(), Bolgeler);
            SupheliSira = 0;
            UstusteSira = 0;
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
        bool dolduruluyor;

        T Bul<T>(string ad) where T : class { return Gorunum.FindName(ad) as T; }

        public Panel()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                Gorunum = (UserControl)XamlReader.Load(s);
            bolgeler = Bul<DataGrid>("Bolgeler");
            pozlar = Bul<DataGrid>("Pozlar");
            foreach (var ad in new[] { "Ekle", "Cokgen", "Sil", "Cerceve", "Yenile", "ExcelB", "Goster", "SupheliB", "HS", "HSE", "Mukerrer", "Fazla", "ArmTanit", "KitTanit", "Bloklar" })
            {
                var k = ad;
                Bul<Button>(ad).Click += (o, e) =>
                {
                    bolgeler.CommitEdit(DataGridEditingUnit.Row, true);
                    if (Komut != null) Komut(k);
                };
            }
            AyarGoster();
            AyarBagla();
        }

        static double Sayi(object o)
        {
            return double.Parse((string)((ComboBoxItem)o).Tag, System.Globalization.CultureInfo.InvariantCulture);
        }

        void AyarBagla()
        {
            Action degisti = () =>
            {
                if (dolduruluyor) return;
                Motor.Ayar.MukerrerDus = Bul<CheckBox>("ADus").IsChecked == true;
                Motor.Ayar.FarkliKatman = Bul<CheckBox>("AKatman").IsChecked == true;
                var t = Bul<ComboBox>("ATol").SelectedItem;
                if (t != null) Motor.Ayar.Tolerans = Sayi(t);
                Durum.Hesapla();
                Goster(null);
            };
            Bul<CheckBox>("ADus").Click += (o, e) => degisti();
            Bul<CheckBox>("AKatman").Click += (o, e) => degisti();
            Bul<ComboBox>("ATol").SelectionChanged += (o, e) => degisti();
        }

        void AyarGoster()
        {
            dolduruluyor = true;
            Bul<CheckBox>("ADus").IsChecked = Motor.Ayar.MukerrerDus;
            Bul<CheckBox>("AKatman").IsChecked = Motor.Ayar.FarkliKatman;
            Bul<TextBlock>("AOzet").Text = (Motor.Ayar.MukerrerDus ? "sayımdan düşülüyor" : "sayıma dahil") + " · " +
                (Motor.Ayar.FarkliKatman ? "" : "aynı katman · ") + "tol. " + Motor.Ayar.Tolerans;
            var c = Bul<ComboBox>("ATol");
            foreach (var i in c.Items) if (Sayi(i) == Motor.Ayar.Tolerans) c.SelectedItem = i;
            dolduruluyor = false;
        }

        public Bolge SeciliBolge { get { return bolgeler.SelectedItem as Bolge; } }
        public PozSatir SeciliPoz { get { return pozlar.SelectedItem as PozSatir; } }

        public void Goster(string cizim)
        {
            if (cizim != null) Bul<TextBlock>("Cizim").Text = cizim;
            AyarGoster();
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
            int fazla = s.Fazlalar.Count;
            Bul<TextBlock>("KMukerrer").Text = fazla.ToString();
            var u = new List<string>();
            if (Durum.Ogeler != null && Durum.Ogeler.Count == 0)
                u.Add("⚠ Bu çizimde tanınan blok yok. Blok listesi ile armatürleri tanıtın.");
            if (fazla > 0) u.Add(fazla + " mükerrer blok " + (Motor.Ayar.MukerrerDus ? "sayımdan düşüldü." : "SAYIMA DAHİL."));
            int ck = s.Ustusteler.Count(t => t.Tur == Motor.Cakisma), yk = s.Ustusteler.Count(t => t.Tur == Motor.Yakin);
            if (ck > 0) u.Add("⚠ " + ck + " yerde farklı pozlar üst üste (sayıldı).");
            if (yk > 0) u.Add(yk + " yerde aynı blok çok yakın (sayıldı).");
            if (s.Birlesen > 0) u.Add(s.Birlesen + " kit işareti, kiti olan armatürle birleşti (1 kit sayıldı).");
            if (s.Cakisan > 0) u.Add("⚠ " + s.Cakisan + " blok birden fazla bölgede, çift sayıldı.");
            if (Durum.Bolgeler.Count > 0 && s.Disarida > 0) u.Add(s.Disarida + " blok bölge dışında (lejant dahil).");
            if (Durum.Gizli > 0) u.Add(Durum.Gizli + " blok kapalı/donuk katmanda, sayılmadı.");
            if (Durum.Bozuk > 0) u.Add("⚠ " + Durum.Bozuk + " bloğun sınırı okunamadı, sayılmadı.");
            Bul<TextBlock>("Uyari").Text = string.Join("\n", u);
        }
    }
}
