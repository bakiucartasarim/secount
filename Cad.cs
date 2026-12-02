using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GrxCAD.ApplicationServices;
using GrxCAD.DatabaseServices;
using GrxCAD.EditorInput;
using GrxCAD.Geometry;
using GrxCAD.Runtime;
using GrxCAD.Windows;
using CadApp = GrxCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SeCount.Komutlar))]

namespace SeCount
{
    // Panel dugmeleri belge komutu calistirir; cizime hicbir sey yazilmaz.
    public class Komutlar
    {
        static Panel panel;
        static readonly Dictionary<string, Durum> durumlar = new Dictionary<string, Durum>();
        static readonly short[] Aci = { 1, 2, 3, 4, 5, 6 };

        static Document Doc { get { return CadApp.DocumentManager.MdiActiveDocument; } }

        static Durum AktifDurum()
        {
            Durum d;
            if (!durumlar.TryGetValue(Doc.Name, out d)) durumlar[Doc.Name] = d = new Durum();
            return d;
        }

        static void Tazele()
        {
            if (panel == null || Doc == null) return;
            panel.Durum = AktifDurum();
            panel.Goster(Path.GetFileName(Doc.Name));
        }

        static bool olayBagli;

        static Panel YeniPanel()
        {
            var p = new Panel();
            p.Komut += k =>
            {
                if (Doc != null) Doc.SendStringToExecute("SC_" + k.ToUpperInvariant() + " ", true, false, false);
            };
            // Bazi ekran kartlarinda WPF bos kalir: yalniz bu panel yazilimla cizilir
            p.Gorunum.Loaded += (o, e) =>
            {
                var h = System.Windows.PresentationSource.FromVisual(p.Gorunum) as System.Windows.Interop.HwndSource;
                if (h != null) h.CompositionTarget.RenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            };
            if (!olayBagli)
            {
                olayBagli = true;
                CadApp.DocumentManager.DocumentActivated += (o, e) => Tazele();
                CadApp.DocumentManager.DocumentToBeDestroyed += (o, e) => { if (e.Document != null) durumlar.Remove(e.Document.Name); };
            }
            return p;
        }

        static Panel pencerePanel, paletPanel;
        static PaletteSet palet;
        static System.Windows.Window pencere;

        // Properties gibi kenara yapisan panel
        [CommandMethod("KESIF", CommandFlags.Session)]
        public void PaletAc()
        {
            bool ilk = palet == null;
            if (ilk)
            {
                paletPanel = YeniPanel();
                var tasiyici = new System.Windows.Forms.Integration.ElementHost
                {
                    Dock = System.Windows.Forms.DockStyle.Fill,
                    BackColor = System.Drawing.Color.White,
                    Child = paletPanel.Gorunum
                };
                var kutu = new System.Windows.Forms.UserControl
                {
                    BackColor = System.Drawing.Color.White, Size = new System.Drawing.Size(390, 720)
                };
                kutu.Controls.Add(tasiyici);
                palet = new PaletteSet("SeCount", new Guid("2B6E0C74-58B1-4D0A-9E6F-1C6A5D3F7B10"));
                palet.Style = PaletteSetStyles.ShowCloseButton | PaletteSetStyles.ShowAutoHideButton |
                              PaletteSetStyles.ShowPropertiesMenu | PaletteSetStyles.Snappable;
                palet.DockEnabled = DockSides.Left | DockSides.Right;
                palet.Add("SeCount", kutu);
                palet.MinimumSize = new System.Drawing.Size(320, 480);
                palet.Size = new System.Drawing.Size(390, 720);
                palet.KeepFocus = true;
            }
            if (pencere != null) pencere.Hide();
            panel = paletPanel;
            palet.Visible = true;
            if (ilk) palet.Dock = DockSides.Left;
            Tazele();
        }

        // Yedek: ayri pencere
        [CommandMethod("KESIFP", CommandFlags.Session)]
        public void PencereAc()
        {
            if (pencere == null)
            {
                pencerePanel = YeniPanel();
                pencere = new System.Windows.Window
                {
                    Title = "SeCount", Width = 410, Height = 760, Content = pencerePanel.Gorunum,
                    ShowInTaskbar = false
                };
                new System.Windows.Interop.WindowInteropHelper(pencere).Owner = CadApp.MainWindow.Handle;
                System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(pencere);
                pencere.Closing += (o, e) => { e.Cancel = true; pencere.Hide(); };
            }
            if (palet != null) palet.Visible = false;
            panel = pencerePanel;
            pencere.Show();
            Tazele();
        }

        static string BlokAdi(BlockReference br, Transaction t)
        {
            return br.IsDynamicBlock
                ? ((BlockTableRecord)t.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead)).Name
                : br.Name;
        }

        // Yazi ya da sekil icin tanim adi; ikisi de degilse null
        static string IsaretAdi(Entity e, List<string> isaretler)
        {
            var dt = e as DBText;
            var mt = e as MText;
            if (dt != null || mt != null)
            {
                var y = Tanimlar.YaziAd(dt != null ? dt.TextString : mt.Text);
                return y == Tanimlar.YaziOn || (isaretler != null && !isaretler.Contains(y)) ? null : y;
            }
            var cv = e as Curve;
            if (cv == null) return null;
            double u = cv.GetDistanceAtParameter(cv.EndParam) - cv.GetDistanceAtParameter(cv.StartParam);
            var tip = e.ObjectId.ObjectClass.DxfName;
            return isaretler == null ? Tanimlar.SekilAd(tip, e.ColorIndex, u, e.Layer)
                                     : Tanimlar.SekilBul(isaretler, tip, e.ColorIndex, u, e.Layer);
        }

        static void IsaretOku(Durum d, ObjectId id, Transaction t, List<string> isaretler, Dictionary<ObjectId, bool> gizli)
        {
            var tip = id.ObjectClass.DxfName;
            bool yazi = tip == "TEXT" || tip == "MTEXT";
            if (!isaretler.Any(i => yazi ? i.StartsWith(Tanimlar.YaziOn, StringComparison.Ordinal)
                                         : i.StartsWith(Tanimlar.SekilOn + tip + "|", StringComparison.Ordinal))) return;
            var e = t.GetObject(id, OpenMode.ForRead) as Entity;
            if (e == null) return;
            string ad;
            try { ad = IsaretAdi(e, isaretler); }
            catch (System.Exception) { return; }      // sonsuz cizgi vb. uzunlugu olmayanlar
            if (ad == null || Motor.TurBul(ad) == Tur.Yok) return;
            bool g;
            if (!gizli.TryGetValue(e.LayerId, out g))
            {
                var l = (LayerTableRecord)t.GetObject(e.LayerId, OpenMode.ForRead);
                gizli[e.LayerId] = g = l.IsOff || l.IsFrozen;
            }
            if (g) { d.Gizli++; return; }
            try
            {
                var x = e.GeometricExtents;
                d.Ogeler.Add(new Oge
                {
                    Ad = ad, Katman = e.Layer, Tur = Motor.TurBul(ad), Id = id,
                    X = (x.MinPoint.X + x.MaxPoint.X) / 2, Y = (x.MinPoint.Y + x.MaxPoint.Y) / 2,
                    W = (x.MaxPoint.X - x.MinPoint.X) / 2, H = (x.MaxPoint.Y - x.MinPoint.Y) / 2
                });
            }
            catch (System.Exception) { d.Bozuk++; }
        }

        static void Oku(Durum d)
        {
            var db = Doc.Database;
            d.Ogeler = new List<Oge>(); d.Gizli = 0; d.Bozuk = 0; d.Eski = false;
            using (var t = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)t.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                var gizli = new Dictionary<ObjectId, bool>();
                var sinif = RXObject.GetClass(typeof(BlockReference));
                var isaretler = Tanimlar.Isaretler;
                foreach (ObjectId id in ms)
                {
                    if (!id.ObjectClass.IsDerivedFrom(sinif))
                    {
                        if (isaretler.Count > 0) IsaretOku(d, id, t, isaretler, gizli);
                        continue;
                    }
                    var br = t.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    string ad = BlokAdi(br, t);
                    var tur = Motor.TurBul(ad);
                    if (tur == Tur.Yok) continue;
                    bool g;
                    if (!gizli.TryGetValue(br.LayerId, out g))
                    {
                        var l = (LayerTableRecord)t.GetObject(br.LayerId, OpenMode.ForRead);
                        gizli[br.LayerId] = g = l.IsOff || l.IsFrozen;
                    }
                    if (g) { d.Gizli++; continue; }
                    try
                    {
                        var e = br.GeometricExtents;
                        d.Ogeler.Add(new Oge
                        {
                            Ad = ad, Katman = br.Layer, Tur = tur, Id = id,
                            X = (e.MinPoint.X + e.MaxPoint.X) / 2, Y = (e.MinPoint.Y + e.MaxPoint.Y) / 2
                        });
                    }
                    catch (System.Exception) { d.Bozuk++; }
                }
                t.Commit();
            }
            Doc.Editor.WriteMessage("\n" + d.Ogeler.Count + " armatür/kit/ek blok okundu.");
        }

        // Komut gövdesi: hata olursa mesaj verir, paneli tazeler
        static void Calistir(Action<Durum, Editor> is_)
        {
            var ed = Doc.Editor;
            try
            {
                var d = AktifDurum();
                if (d.Ogeler == null || d.Eski) { Oku(d); d.Hesapla(); }
                is_(d, ed);
            }
            catch (System.Exception x) { ed.WriteMessage("\nSeCount hatası: " + x.Message); }
            Tazele();
        }

        static void Git(Editor ed, double x, double y)
        {
            using (var v = ed.GetCurrentView())
            {
                var m = (Matrix3d.Rotation(-v.ViewTwist, v.ViewDirection, v.Target) *
                         Matrix3d.Displacement(v.Target - Point3d.Origin) *
                         Matrix3d.PlaneToWorld(v.ViewDirection)).Inverse();
                var c = new Point3d(x, y, 0).TransformBy(m);
                double oran = v.Width / v.Height;
                v.CenterPoint = new Point2d(c.X, c.Y);
                v.Height = 600; v.Width = 600 * oran;
                ed.SetCurrentView(v);
            }
        }

        static ObjectId[] Idler(IEnumerable<Oge> l)
        {
            return l.Distinct().Select(o => (ObjectId)o.Id).Where(i => i.IsValid && !i.IsErased).ToArray();
        }

        static double[] Wcs(Point3d p, Editor ed)
        {
            var w = p.TransformBy(ed.CurrentUserCoordinateSystem);
            return new[] { w.X, w.Y };
        }

        static void BolgeEkle(Durum d, Editor ed, List<double[]> koseler)
        {
            var b = new Bolge { Ad = "BÖLGE " + (d.Bolgeler.Count + 1), Koseler = koseler };
            var o = new PromptStringOptions("\nBölge adı <" + b.Ad + ">: ") { AllowSpaces = true };
            var r = ed.GetString(o);
            if (r.Status == PromptStatus.Cancel) return;
            if (r.Status == PromptStatus.OK && r.StringResult.Trim() != "") b.Ad = r.StringResult.Trim();
            d.Bolgeler.Add(b);
            d.Hesapla();
            TanimIste(d, ed);
            Ciz(d, ed);
        }

        static void Ciz(Durum d, Editor ed)
        {
            var ters = ed.CurrentUserCoordinateSystem.Inverse();
            for (int i = 0; i < d.Bolgeler.Count; i++)
            {
                var k = d.Bolgeler[i].Koseler;
                for (int j = 0; j < k.Count; j++)
                {
                    var n = k[(j + 1) % k.Count];
                    ed.DrawVector(new Point3d(k[j][0], k[j][1], 0).TransformBy(ters),
                                  new Point3d(n[0], n[1], 0).TransformBy(ters), Aci[i % Aci.Length], false);
                }
            }
        }

        [CommandMethod("SC_EKLE", CommandFlags.NoPaperSpace)]
        public void Ekle()
        {
            Calistir((d, ed) =>
            {
                var a = ed.GetPoint("\nBölgenin ilk köşesi: ");
                if (a.Status != PromptStatus.OK) return;
                var b = ed.GetCorner("\nKarşı köşe: ", a.Value);
                if (b.Status != PromptStatus.OK) return;
                Point3d p = a.Value, q = b.Value;
                BolgeEkle(d, ed, new List<double[]> {
                    Wcs(p, ed), Wcs(new Point3d(q.X, p.Y, 0), ed), Wcs(q, ed), Wcs(new Point3d(p.X, q.Y, 0), ed) });
            });
        }

        [CommandMethod("SC_COKGEN", CommandFlags.NoPaperSpace)]
        public void Cokgen()
        {
            Calistir((d, ed) =>
            {
                var k = new List<double[]>();
                Point3d? son = null;
                while (true)
                {
                    var o = new PromptPointOptions(son == null ? "\nİlk nokta: " : "\nSonraki nokta <Enter = kapat>: ");
                    o.AllowNone = son != null;
                    if (son != null) { o.UseBasePoint = true; o.BasePoint = son.Value; }
                    var r = ed.GetPoint(o);
                    if (r.Status == PromptStatus.None) break;
                    if (r.Status != PromptStatus.OK) return;
                    if (son != null) ed.DrawVector(son.Value, r.Value, 7, false);
                    son = r.Value;
                    k.Add(Wcs(r.Value, ed));
                }
                if (k.Count < 3) { ed.WriteMessage("\nEn az 3 nokta gerekli."); return; }
                BolgeEkle(d, ed, k);
            });
        }

        [CommandMethod("SC_SIL")]
        public void Sil()
        {
            Calistir((d, ed) =>
            {
                var b = panel == null ? null : panel.SeciliBolge;
                if (b == null) { ed.WriteMessage("\nÖnce panelden bir bölge seçin."); return; }
                d.Bolgeler.Remove(b);
                d.Hesapla();
                ed.UpdateScreen();
                ed.Regen();
                Ciz(d, ed);
            });
        }

        [CommandMethod("SC_CERCEVE")]
        public void Cerceve() { Calistir((d, ed) => Ciz(d, ed)); }

        [CommandMethod("SC_YENILE")]
        public void Yenile() { Calistir((d, ed) => { Oku(d); d.Hesapla(); TanimIste(d, ed); }); }

        [CommandMethod("SC_GOSTER", CommandFlags.Modal | CommandFlags.Redraw)]
        public void Goster()
        {
            Calistir((d, ed) =>
            {
                var p = panel == null ? null : panel.SeciliPoz;
                if (p == null) { ed.WriteMessage("\nÖnce panelden bir poz seçin."); return; }
                var kitler = p.Ogeler.Where(o => d.Sonuc.Kitler.ContainsKey(o)).Select(o => d.Sonuc.Kitler[o]).Distinct().ToList();
                ed.SetImpliedSelection(Idler(p.Ogeler.Concat(kitler)));
                ed.WriteMessage("\n" + p.Poz + ": " + p.Ogeler.Distinct().Count() + " ürün + " + kitler.Count + " kit seçildi.");
            });
        }

        [CommandMethod("SC_SUPHELIB", CommandFlags.Modal | CommandFlags.Redraw | CommandFlags.NoPaperSpace)]
        public void SupheliGit()
        {
            Calistir((d, ed) =>
            {
                var l = d.Sonuc.Supheli;
                if (l.Count == 0) { ed.WriteMessage("\nŞüpheli kit yok."); return; }
                var o = l[d.SupheliSira % l.Count];
                d.SupheliSira++;
                Git(ed, o.X, o.Y);
                var grup = Motor.SupheliGrup(o, d.Ogeler, d.Sonuc);
                ed.SetImpliedSelection(Idler(grup));
                ed.WriteMessage("\nŞüpheli kit " + ((d.SupheliSira - 1) % l.Count + 1) + " / " + l.Count + ": " +
                    grup.Count(g => g.Tur == Tur.Armatur) + " ürün, " + grup.Count(g => g.Tur == Tur.Kit) + " kit seçildi.");
            });
        }

        [CommandMethod("SC_EXCELB")]
        public void Excel()
        {
            Calistir((d, ed) =>
            {
                if (d.Bolgeler.Count == 0) { ed.WriteMessage("\nÖnce en az bir bölge ekleyin."); return; }
                var ad = Path.GetFileNameWithoutExtension(Doc.Name);
                var dlg = new System.Windows.Forms.SaveFileDialog
                {
                    Filter = "Excel (*.xlsx)|*.xlsx", FileName = ad + "_SECOUNT.xlsx",
                    InitialDirectory = Path.IsPathRooted(Doc.Name) ? Path.GetDirectoryName(Doc.Name) : ""
                };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                ExcelYaz.Yaz(dlg.FileName, ad, d.Bolgeler, d.Sonuc, true);
                ed.WriteMessage("\nYazıldı: " + dlg.FileName);
            });
        }

        static void TanimDegisti(Durum d)
        {
            foreach (var t in durumlar.Values) t.Eski = true;
            Oku(d);
            d.Hesapla();
        }

        static void Tanit(string tur)
        {
            Calistir((d, ed) =>
            {
                bool kit = tur == Tanimlar.Kit;
                var l = new Dictionary<string, string>();
                while (true)
                {
                    var o = new PromptEntityOptions(kit
                        ? "\nKit bloğunu, yazısını ya da çizgisini seçin <Enter = bitir>: "
                        : "\n" + tur + " olarak sayılacak bloğu seçin <Enter = bitir>: ");
                    if (!kit)
                    {
                        o.SetRejectMessage("\nBu bir blok değil.");
                        o.AddAllowedClass(typeof(BlockReference), true);
                    }
                    o.AllowNone = true;
                    var r = ed.GetEntity(o);
                    if (r.Status != PromptStatus.OK) break;
                    string ad = null;
                    using (var t = Doc.Database.TransactionManager.StartTransaction())
                    {
                        var e = t.GetObject(r.ObjectId, OpenMode.ForRead) as Entity;
                        var br = e as BlockReference;
                        if (br != null) ad = BlokAdi(br, t);
                        else if (e != null) try { ad = IsaretAdi(e, null); } catch (System.Exception) { }
                        t.Commit();
                    }
                    if (ad == null) { ed.WriteMessage("\nBu nesne kit olarak tanıtılamaz (blok, yazı ya da çizgi/daire seçin)."); continue; }
                    if (ad.StartsWith("*")) { ed.WriteMessage("\nAdsız blok tanıtılamaz."); continue; }
                    // Armaturu yanlislikla kit yapma
                    var eski = l.ContainsKey(ad) ? l[ad] : Tanimlar.Bul(ad);
                    if (kit && (eski == Tanimlar.Armatur || eski == Tanimlar.Kitli))
                    {
                        var s = new PromptKeywordOptions("\n" + ad + " şu an " + eski + ". Kit yapılsın mı") { AllowNone = true };
                        s.Keywords.Add("Evet"); s.Keywords.Add("Hayir");
                        s.Keywords.Default = "Hayir";
                        var kr = ed.GetKeywords(s);
                        if (kr.Status != PromptStatus.OK || kr.StringResult != "Evet") continue;
                    }
                    l[ad] = tur;
                    ed.WriteMessage("\n" + ad + " → " + tur);
                }
                if (l.Count == 0) return;
                Tanimlar.Ayarla(l);
                TanimDegisti(d);
            });
        }

        [CommandMethod("SC_ARMTANIT", CommandFlags.NoPaperSpace)]
        public void ArmTanit() { Tanit(Tanimlar.Armatur); }

        [CommandMethod("SC_KITTANIT", CommandFlags.NoPaperSpace)]
        public void KitTanit() { Tanit(Tanimlar.Kit); }

        [CommandMethod("SC_BLOKLAR")]
        public void Bloklar() { Calistir((d, ed) => BlokSec(d, ed)); }

        // Cizimde hic taninan blok yoksa listeyi acar
        static void TanimIste(Durum d, Editor ed)
        {
            if (d.Ogeler.Count > 0) return;
            ed.WriteMessage("\nBu çizimde tanınan blok yok: armatürleri listeden seçip Kaydet'e basın.");
            BlokSec(d, ed);
        }

        static void BlokSec(Durum d, Editor ed)
        {
            var adet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> bolgede = null;
            if (d.Bolgeler.Count > 0)
            {
                // Sayilan bloklar panelle ayni kaynaktan
                bolgede = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var g in d.Bolgeler.SelectMany(z => z.Icerik).GroupBy(z => z.Ad)) bolgede[g.Key] = g.Count();
            }
            var db = Doc.Database;
            using (var t = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)t.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var br = t.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    var ad = BlokAdi(br, t);
                    if (ad.StartsWith("*")) continue;
                    int n;
                    adet.TryGetValue(ad, out n);
                    adet[ad] = n + 1;
                    if (bolgede == null || Motor.TurBul(ad) != Tur.Yok) continue;
                    var l = (LayerTableRecord)t.GetObject(br.LayerId, OpenMode.ForRead);
                    if (l.IsOff || l.IsFrozen) continue;
                    try
                    {
                        var x = br.GeometricExtents;
                        double mx = (x.MinPoint.X + x.MaxPoint.X) / 2, my = (x.MinPoint.Y + x.MaxPoint.Y) / 2;
                        int kac = d.Bolgeler.Count(z => Motor.Icinde(mx, my, z.Koseler));
                        if (kac == 0) continue;
                        bolgede.TryGetValue(ad, out n);
                        bolgede[ad] = n + kac;
                    }
                    catch (System.Exception) { }      // siniri olmayan blok
                }
                t.Commit();
            }
            foreach (var ad in Tanimlar.Isaretler) adet[ad] = d.Ogeler.Count(o => o.Ad == ad);
            if (adet.Count == 0) { ed.WriteMessage("\nÇizimde blok yok."); return; }
            var b = new BlokPencere(adet, bolgede);
            new System.Windows.Interop.WindowInteropHelper(b.Pencere).Owner = CadApp.MainWindow.Handle;
            b.Pencere.Loaded += (o, e) =>
            {
                var h = System.Windows.PresentationSource.FromVisual(b.Pencere) as System.Windows.Interop.HwndSource;
                if (h != null) h.CompositionTarget.RenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            };
            b.Pencere.ShowDialog();
            if (!b.Kaydedildi) return;
            b.Uygula();
            TanimDegisti(d);
        }

        // Mukerrer > cakisma > yakin sirasiyla gezer; hicbir sey silmez
        [CommandMethod("SC_MUKERRER", CommandFlags.Modal | CommandFlags.Redraw | CommandFlags.NoPaperSpace)]
        public void MukerrerGit()
        {
            Calistir((d, ed) =>
            {
                TanimIste(d, ed);
                if (d.Bolgeler.Count == 0 && d.Sonuc.Ustusteler.Count == 0) d.Hesapla();
                var l = d.Sonuc.Ustusteler;
                if (l.Count == 0) { ed.WriteMessage("\nÜst üste binen blok yok."); return; }
                int i = d.UstusteSira++ % l.Count;
                var u = l[i];
                Git(ed, u.Ogeler[0].X, u.Ogeler[0].Y);
                ed.SetImpliedSelection(Idler(u.Ogeler));
                ed.WriteMessage("\n" + (i + 1) + " / " + l.Count + "  " + u.Tur + ": " +
                    string.Join(" + ", u.Ogeler.Select(o => o.Ad + " (" + o.Katman + ")")));
            });
        }

        [CommandMethod("SC_FAZLA", CommandFlags.Modal | CommandFlags.Redraw | CommandFlags.NoPaperSpace)]
        public void FazlaSec()
        {
            Calistir((d, ed) =>
            {
                TanimIste(d, ed);
                if (d.Bolgeler.Count == 0 && d.Sonuc.Ustusteler.Count == 0) d.Hesapla();
                var f = d.Sonuc.Fazlalar;
                ed.SetImpliedSelection(Idler(f));
                ed.WriteMessage("\n" + f.Count + " fazla blok seçildi (silinmedi).");
            });
        }

        // --- HS / HSE: benzerleri sec ---
        // Anahtar: nesne tipi + katman + (blok ise) blok adi
        static string Anahtar(ObjectId id, Transaction t)
        {
            var e = t.GetObject(id, OpenMode.ForRead) as Entity;
            if (e == null) return null;
            var br = e as BlockReference;
            return id.ObjectClass.DxfName + "|" + e.Layer + "|" + (br == null ? "" : BlokAdi(br, t));
        }

        static void Benzer(Editor ed, IEnumerable<ObjectId> ornekler)
        {
            var o = new PromptKeywordOptions("\nNerede aransın") { AllowNone = true };
            o.Keywords.Add("Tumu"); o.Keywords.Add("Alan");
            o.Keywords.Default = "Tumu";
            var kr = ed.GetKeywords(o);
            if (kr.Status != PromptStatus.OK && kr.Status != PromptStatus.None) return;
            object hl = CadApp.GetSystemVariable("HIGHLIGHT");
            var bulunan = new List<ObjectId>();
            using (var t = Doc.Database.TransactionManager.StartTransaction())
            {
                var anahtarlar = new HashSet<string>(ornekler.Select(i => Anahtar(i, t)).Where(a => a != null));
                var tipler = new HashSet<string>(anahtarlar.Select(a => a.Substring(0, a.IndexOf('|'))));
                IEnumerable<ObjectId> adaylar;
                if (kr.StringResult == "Alan")
                {
                    PromptSelectionResult s;
                    CadApp.SetSystemVariable("HIGHLIGHT", 0);
                    try { s = ed.GetSelection(); }
                    finally { CadApp.SetSystemVariable("HIGHLIGHT", hl); }
                    if (s.Status != PromptStatus.OK) return;
                    adaylar = s.Value.GetObjectIds();
                }
                else
                    adaylar = ((BlockTableRecord)t.GetObject(Doc.Database.CurrentSpaceId, OpenMode.ForRead)).Cast<ObjectId>();
                foreach (var id in adaylar)
                    if (tipler.Contains(id.ObjectClass.DxfName) && anahtarlar.Contains(Anahtar(id, t))) bulunan.Add(id);
                t.Commit();
            }
            ed.SetImpliedSelection(bulunan.ToArray());
            ed.WriteMessage("\n" + bulunan.Count + " nesne seçildi.");
        }

        static void Dene(Action<Editor> is_)
        {
            var ed = Doc.Editor;
            try { is_(ed); }
            catch (System.Exception x) { ed.WriteMessage("\nSeCount hatası: " + x.Message); }
        }

        [CommandMethod("SC_HS", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Hs()
        {
            Dene(ed =>
            {
                var s = ed.SelectImplied();
                if (s.Status == PromptStatus.OK) ed.SetImpliedSelection(new ObjectId[0]);
                else s = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nÖrnek nesne(ler)i seçin: " });
                if (s.Status == PromptStatus.OK) Benzer(ed, s.Value.GetObjectIds());
            });
        }

        [CommandMethod("SC_HSE", CommandFlags.Modal | CommandFlags.Redraw)]
        public void Hse()
        {
            Dene(ed =>
            {
                var l = new List<ObjectId>();
                foreach (var m in new[] { "\n1. bloğu seçin: ", "\n2. bloğu (kit) seçin: " })
                {
                    var o = new PromptEntityOptions(m);
                    o.SetRejectMessage("\nBu bir blok değil.");
                    o.AddAllowedClass(typeof(BlockReference), true);
                    var r = ed.GetEntity(o);
                    if (r.Status != PromptStatus.OK) return;
                    l.Add(r.ObjectId);
                }
                Benzer(ed, l);
            });
        }
    }
}
