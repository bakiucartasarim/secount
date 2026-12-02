;;; HizliBenzer.lsp - GstarCAD / AutoCAD icin hizli SELECTSIMILAR
;;; Komutlar: HS  (benzerleri sec)
;;;           HSE (iki blok sectirir, ikisinin benzerlerini birlikte secer)
;;; Eslesme: nesne tipi + katman + (blok ise) blok adi. Dinamik bloklar dahil.
;;; Bulunan nesneler dogrudan secili gelir.
;;; Cizimde hicbir nesneyi degistirmez.

(vl-load-com)

;; ssget joker karakterlerini etkisizlestir
(defun hb:esc (s / i c r)
  (setq i 1 r "")
  (while (<= i (strlen s))
    (setq c (substr s i 1))
    (if (member c '("#" "@" "." "*" "?" "~" "[" "]" "-" "," "`"))
      (setq r (strcat r "`" c))
      (setq r (strcat r c)))
    (setq i (1+ i)))
  r)

;; Dinamik blogun gercek adi; *U adlari onbellege alinir.
(defun hb:bname (e d / n x r)
  (setq n (cdr (assoc 2 d)))
  (cond
    ((not (wcmatch (strcase n) "`*U*")) n)
    ((setq x (assoc n hb-cache)) (cdr x))
    (t
     (setq r (vl-catch-all-apply
               '(lambda () (vla-get-effectivename (vlax-ename->vla-object e)))))
     (if (or (vl-catch-all-error-p r) (null r)) (setq r n))
     (setq hb-cache (cons (cons n r) hb-cache))
     r)))

;; Nesnenin eslesme anahtari: (tip katman blokadi)
(defun hb:key (e / d)
  (setq d (entget e))
  (list (strcase (cdr (assoc 0 d)))
        (strcase (cdr (assoc 8 d)))
        (if (= (cdr (assoc 0 d)) "INSERT") (strcase (hb:bname e d)) "")))

;; Anahtar listesinden ssget suzgeci
(defun hb:filter (keys / f)
  (setq f (list '(-4 . "<OR")))
  (foreach k keys
    (setq f (append f
                    (list '(-4 . "<AND")
                          (cons 0 (car k))
                          (cons 8 (hb:esc (cadr k))))
                    (if (= (car k) "INSERT")
                      (list (cons 2 (strcat (hb:esc (caddr k)) ",`*U*"))))
                    (list '(-4 . "AND>")))))
  (append f (list '(-4 . "OR>"))))

(defun hb:err (m)
  (if hl (setvar "HIGHLIGHT" hl))
  (if (and m (not (wcmatch (strcase m) "*CANCEL*,*QUIT*,*BREAK*")))
    (princ (strcat "\nHata: " m)))
  (princ))

;; Anahtarlara uyan nesneleri bulur ve secer. hl ve hb-cache cagirandan gelir.
(defun hb:run (keys / ss res e i n flt mode hasins tab)
  (foreach k keys (if (= (car k) "INSERT") (setq hasins t)))

  ;; Kapsam
  (initget "Tumu Alan")
  (setq mode (getkword "\nNerede aransin [Tumu/Alan] <Tumu>: "))
  (setq flt (hb:filter keys))
  (if (= mode "Alan")
    (progn
      (princ "\nAlani pencere ile secin: ")
      (setq hl (getvar "HIGHLIGHT"))
      (setvar "HIGHLIGHT" 0)
      (setq ss (ssget flt)))
    (progn
      (setq tab (if (and (= (getvar "TILEMODE") 0) (= (getvar "CVPORT") 1))
                  (getvar "CTAB")
                  "Model"))
      (setq ss (ssget "_X" (append (list (cons 410 (hb:esc tab))) flt)))))

  ;; Dinamik bloklari gercek adina gore ayikla
  (if (and ss hasins)
    (progn
      (setq res (ssadd) i 0 n (sslength ss))
      (while (< i n)
        (setq e (ssname ss i))
        (if (member (hb:key e) keys) (ssadd e res))
        (setq i (1+ i)))
      (setq ss res)))

  ;; Sonuc
  (if (or (null ss) (= (sslength ss) 0))
    (princ "\nBenzer nesne bulunamadi.")
    (progn
      (setq n (sslength ss))
      (if (null hl) (setq hl (getvar "HIGHLIGHT")))
      (setvar "HIGHLIGHT" 0)
      (command "_.SELECT" ss "")
      (setvar "HIGHLIGHT" hl)
      (sssetfirst nil ss)
      (princ (strcat "\n" (itoa n) " nesne secildi."))))
  (if hl (setvar "HIGHLIGHT" hl)))

;; HS: bir ya da birkac ornek nesneden benzerleri secer
(defun c:HS (/ *error* hb-cache hl src keys k i)
  (setq *error* hb:err)
  (setq src (ssget "_I"))
  (if src
    (sssetfirst nil nil)
    (progn
      (princ "\nOrnek nesne(ler)i secin: ")
      (setq src (ssget))))
  (if (null src)
    (princ "\nNesne secilmedi.")
    (progn
      (setq i 0)
      (repeat (sslength src)
        (setq k (hb:key (ssname src i)))
        (if (not (member k keys)) (setq keys (cons k keys)))
        (setq i (1+ i)))
      (hb:run keys)))
  (princ))

;; Blok sectirir; bos tiklamada tekrar sorar, Enter/sag tik ile nil doner.
(defun hb:pick (msg / r e done)
  (while (not done)
    (setvar "ERRNO" 0)
    (setq r (entsel msg))
    (cond
      ((and r (= (cdr (assoc 0 (entget (car r)))) "INSERT"))
       (setq e (car r) done t))
      (r (princ "\nBu bir blok degil, tekrar secin."))
      ((= (getvar "ERRNO") 7) (princ "\nBos yere tiklandi, tekrar secin."))
      (t (setq done t))))
  e)

;; HSE: once birinci, sonra kit blogu; ikisinin tum benzerlerini birlikte secer
(defun c:HSE (/ *error* hb-cache hl e1 e2 k1 k2)
  (setq *error* hb:err)
  (sssetfirst nil nil)
  (if (and (setq e1 (hb:pick "\n1. blogu secin: "))
           (setq e2 (hb:pick "\n2. blogu (kit) secin: ")))
    (progn
      (setq k1 (hb:key e1) k2 (hb:key e2))
      (hb:run (if (equal k1 k2) (list k1) (list k1 k2))))
    (princ "\nIki blok secilmedi, iptal."))
  (princ))

(princ "\nHizliBenzer yuklendi. Komutlar: HS, HSE")
(princ)
