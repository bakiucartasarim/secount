using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GrxCAD.ApplicationServices;
using GrxCAD.DatabaseServices;
using GrxCAD.EditorInput;
using GrxCAD.Geometry;
using GrxCAD.Runtime;
using CadApp = GrxCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(KesifPanel.Komutlar))]

namespace KesifPanel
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
                if (Doc != null) Doc.SendStringToExecute("KP4_" + k.ToUpperInvariant() + " ", true, false, false);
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

        static Panel pencerePanel;
        static System.Windows.Window pencere;

        [CommandMethod("KESIFAC4", CommandFlags.Session)]
        public void PencereAc()
        {
            if (pencere == null)
            {
                pencerePanel = YeniPanel();
                pencere = new System.Windows.Window
                {
                    Title = "Aydınlatma Keşfi", Width = 410, Height = 760, Content = pencerePanel.Gorunum,
                    ShowInTaskbar = false
                };
                new System.Windows.Interop.WindowInteropHelper(pencere).Owner = CadApp.MainWindow.Handle;
                System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(pencere);
                pencere.Closing += (o, e) => { e.Cancel = true; pencere.Hide(); };
            }
            panel = pencerePanel;
            pencere.Show();
            Tazele();
        }

        static void Oku(Durum d)
        {
            var db = Doc.Database;
            d.Ogeler = new List<Oge>(); d.Gizli = 0; d.Bozuk = 0;
            using (var t = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)t.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                var gizli = new Dictionary<ObjectId, bool>();
                var sinif = RXObject.GetClass(typeof(BlockReference));
                foreach (ObjectId id in ms)
                {
                    if (!id.ObjectClass.IsDerivedFrom(sinif)) continue;
                    var br = t.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    string ad = br.Name;
                    if (br.IsDynamicBlock)
                        ad = ((BlockTableRecord)t.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead)).Name;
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
                            Ad = ad, Tur = tur, Id = id,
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
                if (d.Ogeler == null) Oku(d);
                is_(d, ed);
            }
            catch (System.Exception x) { ed.WriteMessage("\nKeşif hatası: " + x.Message); }
            Tazele();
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

        [CommandMethod("KP4_EKLE", CommandFlags.NoPaperSpace)]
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

        [CommandMethod("KP4_COKGEN", CommandFlags.NoPaperSpace)]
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

        [CommandMethod("KP4_SIL")]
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

        [CommandMethod("KP4_CERCEVE")]
        public void Cerceve() { Calistir((d, ed) => Ciz(d, ed)); }

        [CommandMethod("KP4_YENILE")]
        public void Yenile() { Calistir((d, ed) => { Oku(d); d.Hesapla(); }); }

        [CommandMethod("KP4_GOSTER", CommandFlags.Modal | CommandFlags.Redraw)]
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

        [CommandMethod("KP4_SUPHELIB", CommandFlags.Modal | CommandFlags.Redraw | CommandFlags.NoPaperSpace)]
        public void SupheliGit()
        {
            Calistir((d, ed) =>
            {
                var l = d.Sonuc.Supheli;
                if (l.Count == 0) { ed.WriteMessage("\nŞüpheli kit yok."); return; }
                var o = l[d.SupheliSira % l.Count];
                d.SupheliSira++;
                using (var v = ed.GetCurrentView())
                {
                    var m = (Matrix3d.Rotation(-v.ViewTwist, v.ViewDirection, v.Target) *
                             Matrix3d.Displacement(v.Target - Point3d.Origin) *
                             Matrix3d.PlaneToWorld(v.ViewDirection)).Inverse();
                    var c = new Point3d(o.X, o.Y, 0).TransformBy(m);
                    double oran = v.Width / v.Height;
                    v.CenterPoint = new Point2d(c.X, c.Y);
                    v.Height = 600; v.Width = 600 * oran;
                    ed.SetCurrentView(v);
                }
                var grup = Motor.SupheliGrup(o, d.Ogeler, d.Sonuc);
                ed.SetImpliedSelection(Idler(grup));
                ed.WriteMessage("\nŞüpheli kit " + ((d.SupheliSira - 1) % l.Count + 1) + " / " + l.Count + ": " +
                    grup.Count(g => g.Tur == Tur.Armatur) + " ürün, " + grup.Count(g => g.Tur == Tur.Kit) + " kit seçildi.");
            });
        }

        [CommandMethod("KP4_EXCELB")]
        public void Excel()
        {
            Calistir((d, ed) =>
            {
                if (d.Bolgeler.Count == 0) { ed.WriteMessage("\nÖnce en az bir bölge ekleyin."); return; }
                var ad = Path.GetFileNameWithoutExtension(Doc.Name);
                var dlg = new System.Windows.Forms.SaveFileDialog
                {
                    Filter = "Excel (*.xlsx)|*.xlsx", FileName = ad + "_KESIF.xlsx",
                    InitialDirectory = Path.IsPathRooted(Doc.Name) ? Path.GetDirectoryName(Doc.Name) : ""
                };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                ExcelYaz.Yaz(dlg.FileName, ad, d.Bolgeler, d.Sonuc, true);
                ed.WriteMessage("\nYazıldı: " + dlg.FileName);
            });
        }
    }
}
