using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SeCount
{
    public static class ExcelYaz
    {
        static int Rgb(int r, int g, int b) { return r | (g << 8) | (b << 16); }

        public static void Yaz(string yol, string baslik, List<Bolge> bolgeler, Sonuc s, bool ac)
        {
            var tip = Type.GetTypeFromProgID("Excel.Application");
            if (tip == null) throw new Exception("Excel bulunamadı.");
            dynamic x = Activator.CreateInstance(tip);
            bool acik = false;
            try
            {
                x.Visible = false;
                x.DisplayAlerts = false;
                dynamic wb = x.Workbooks.Add();
                while (wb.Worksheets.Count < 4) wb.Worksheets.Add(After: wb.Worksheets[wb.Worksheets.Count]);
                Kesif(wb.Worksheets[1], baslik, s);
                Dagilim(wb.Worksheets[2], bolgeler, s);
                Supheli(wb.Worksheets[3], bolgeler, s);
                Mukerrer(wb.Worksheets[4], s);
                wb.Worksheets[1].Activate();
                wb.SaveAs(yol, 51);
                if (ac) { x.DisplayAlerts = true; x.Visible = true; x.UserControl = true; acik = true; }
                else wb.Close(false);
            }
            finally
            {
                if (!acik) x.Quit();
                Marshal.ReleaseComObject(x);
            }
        }

        static void Baslik(dynamic r)
        {
            r.Font.Bold = true;
            r.Font.Color = Rgb(255, 255, 255);
            r.Interior.Color = Rgb(92, 64, 51);
            r.HorizontalAlignment = -4108;
            r.VerticalAlignment = -4108;
            r.WrapText = true;
        }

        static void Cerceve(dynamic r)
        {
            r.Borders.LineStyle = 1;
            r.Borders.Color = Rgb(190, 180, 170);
            r.VerticalAlignment = -4108;
        }

        static void Kesif(dynamic w, string baslik, Sonuc s)
        {
            w.Name = "KEŞİF";
            w.Range["A1:G1"].Merge();
            w.Range["A1"].Value2 = baslik;
            w.Range["A1"].Font.Size = 14;
            w.Range["A1"].Font.Bold = true;
            w.Range["A1:G1"].HorizontalAlignment = -4108;
            w.Range["A1:G1"].VerticalAlignment = -4108;
            w.Range["A1:G1"].Interior.Color = Rgb(239, 230, 216);
            w.Rows[1].RowHeight = 32;
            var h = new[] { "SIRA NO", "RESİM", "POZ NO", "AYDINLATMA TİPİ", "AÇIKLAMA", "NOT", "ADET" };
            var g = new[] { 8, 14, 34, 46, 24, 24, 11 };
            for (int i = 0; i < 7; i++) { w.Cells[2, i + 1].Value2 = h[i]; w.Columns[i + 1].ColumnWidth = g[i]; }
            Baslik(w.Range["A2:G2"]);
            w.Rows[2].RowHeight = 28;
            int r = 3;
            foreach (var st in s.Satirlar.Where(t => !t.Bilgi))
            {
                w.Cells[r, 1].Value2 = r - 2;
                w.Cells[r, 3].Value2 = st.Poz;
                w.Cells[r, 7].Value2 = st.Toplam;
                if (st.Kitli) w.Range["A" + r + ":G" + r].Interior.Color = Rgb(255, 243, 214);
                r++;
            }
            if (r > 3)
            {
                Cerceve(w.Range["A3:G" + (r - 1)]);
                w.Range["G3:G" + (r - 1)].NumberFormat = "#,##0";
                w.Range["G3:G" + (r - 1)].Font.Bold = true;
                w.Range["A3:A" + (r - 1)].HorizontalAlignment = -4108;
                w.Range["D3:D" + (r - 1)].WrapText = true;
            }
            w.PageSetup.Zoom = false;
            w.PageSetup.FitToPagesWide = 1;
            w.PageSetup.FitToPagesTall = false;
            w.PageSetup.PrintTitleRows = "$2:$2";
            Dondur(w, 2, 0);
        }

        static void Dagilim(dynamic w, List<Bolge> bolgeler, Sonuc s)
        {
            w.Name = "BÖLGELER";
            int n = bolgeler.Count;
            w.Cells[1, 1].Value2 = "POZ";
            for (int b = 0; b < n; b++)
            {
                w.Cells[1, b + 2].Value2 = bolgeler[b].Ad;
                w.Columns[b + 2].ColumnWidth = 14;
            }
            w.Cells[1, n + 2].Value2 = "TOPLAM";
            w.Columns[1].ColumnWidth = 38;
            w.Columns[n + 2].ColumnWidth = 13;
            Baslik(w.Range[w.Cells[1, 1], w.Cells[1, n + 2]]);
            int r = 2;
            foreach (var st in s.Satirlar)
            {
                w.Cells[r, 1].Value2 = st.Poz;
                for (int b = 0; b < n; b++) if (st.Bolgeler[b] != 0) w.Cells[r, b + 2].Value2 = st.Bolgeler[b];
                w.Cells[r, n + 2].FormulaR1C1 = "=SUM(RC2:RC" + (n + 1) + ")";
                if (st.Bilgi) w.Range[w.Cells[r, 1], w.Cells[r, n + 2]].Font.Italic = true;
                r++;
            }
            Cerceve(w.Range[w.Cells[1, 1], w.Cells[r - 1, n + 2]]);
            w.Range[w.Cells[2, n + 2], w.Cells[r, n + 2]].Font.Bold = true;
            Dondur(w, 1, 1);
        }

        static void Supheli(dynamic w, List<Bolge> bolgeler, Sonuc s)
        {
            w.Name = "ŞÜPHELİ";
            w.Columns[1].ColumnWidth = 60; w.Columns[2].ColumnWidth = 18; w.Columns[3].ColumnWidth = 18;
            w.Cells[1, 1].Value2 = "KONTROL"; w.Cells[1, 2].Value2 = "X"; w.Cells[1, 3].Value2 = "Y";
            Baslik(w.Range["A1:C1"]);
            int r = 2;
            foreach (var o in s.Supheli)
            {
                var b = bolgeler.FirstOrDefault(t => t.Icerik.Contains(o));
                w.Cells[r, 1].Value2 = "Armatüre bağlanamayan kit" + (b == null ? "" : " - " + b.Ad);
                w.Cells[r, 2].Value2 = Math.Round(o.X, 1);
                w.Cells[r, 3].Value2 = Math.Round(o.Y, 1);
                r++;
            }
            w.Cells[r++, 1].Value2 = "Bölge dışında kalan blok (lejant dahil): " + s.Disarida;
            w.Cells[r++, 1].Value2 = "Kiti olan armatürle birleşen kit işareti: " + s.Birlesen;
            w.Cells[r, 1].Value2 = "Birden fazla bölgede sayılan blok: " + s.Cakisan;
        }

        static void Mukerrer(dynamic w, Sonuc s)
        {
            w.Name = "MÜKERRER";
            var h = new[] { "TÜR", "BLOK", "KATMAN", "ADET", "X", "Y" };
            var g = new[] { 14, 44, 34, 8, 16, 16 };
            for (int i = 0; i < 6; i++) { w.Cells[1, i + 1].Value2 = h[i]; w.Columns[i + 1].ColumnWidth = g[i]; }
            Baslik(w.Range["A1:F1"]);
            int r = 2;
            foreach (var u in s.Ustusteler)
            {
                w.Cells[r, 1].Value2 = u.Tur;
                w.Cells[r, 2].Value2 = string.Join(" + ", u.Ogeler.Select(o => o.Ad).Distinct());
                w.Cells[r, 3].Value2 = string.Join(" + ", u.Ogeler.Select(o => o.Katman).Distinct());
                w.Cells[r, 4].Value2 = u.Ogeler.Count;
                w.Cells[r, 5].Value2 = Math.Round(u.Ogeler[0].X, 1);
                w.Cells[r, 6].Value2 = Math.Round(u.Ogeler[0].Y, 1);
                r++;
            }
            r++;
            w.Cells[r, 1].Value2 = "Mükerrer fazlası " + s.Fazlalar.Count + " blok | sayımdan düşüldü: " +
                (Motor.Ayar.MukerrerDus ? "EVET" : "HAYIR") + " | farklı katman dahil: " +
                (Motor.Ayar.FarkliKatman ? "EVET" : "HAYIR") + " | tolerans: " + Motor.Ayar.Tolerans;
            Dondur(w, 1, 0);
        }

        static void Dondur(dynamic w, int satir, int sutun)
        {
            w.Activate();
            dynamic p = w.Application.ActiveWindow;
            p.FreezePanes = false;
            p.SplitRow = satir; p.SplitColumn = sutun;
            p.FreezePanes = true;
            p.DisplayGridlines = false;
        }
    }
}
