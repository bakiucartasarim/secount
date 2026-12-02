;;; KESIF.lsp - GstarCAD / AutoCAD aydinlatma kesif araci
;;; Komut: KESIFL
;;; Bolge (kat) cerceveletir, kat carpani sorar, armaturleri kitli/kitsiz sayar,
;;; CSV (Excel) yazar. Cizimde hicbir nesneyi degistirmez.

(vl-load-com)

;; --- Ayarlar ---------------------------------------------------------------
;; Buyuk harfle yazin. ? = tek karakter (Turkce harf sorunu olmasin diye).
(setq *ks-arm* "L#*,?Z##*")                ; armatur bloklari (kit eslesir)
(setq *ks-ek*  "VARLIK SENS*,(E) TAKS*")   ; kitsiz sayilacak ek bloklar
(setq *ks-kit* "ACIL AYD*KIT,AC?L AYD*K?T") ; acil kit blogu
(setq *ks-mesafe* 150.0)                   ; kit - armatur en fazla merkez uzakligi (cizim birimi)
;; ---------------------------------------------------------------------------

;; Gercek blok adi (dinamik bloklar dahil)
(defun ks:bname (e d / n x r)
  (setq n (cdr (assoc 2 d)))
  (cond
    ((not (wcmatch (strcase n) "`*U*")) n)
    ((setq x (assoc n ks-cache)) (cdr x))
    (t
     (setq r (vl-catch-all-apply
               '(lambda () (vla-get-effectivename (vlax-ename->vla-object e)))))
     (if (or (vl-catch-all-error-p r) (null r)) (setq r n))
     (setq ks-cache (cons (cons n r) ks-cache))
     r)))

;; Katman donuk ya da kapali mi
(defun ks:gizli (l / x d)
  (if (setq x (assoc l ks-kat))
    (cdr x)
    (progn
      (setq d (tblsearch "LAYER" l))
      (setq x (and d
                   (or (= 1 (logand 1 (cdr (assoc 70 d))))
                       (< (cdr (assoc 62 d)) 0))))
      (setq ks-kat (cons (cons l x) ks-kat))
      x)))

;; Seklin gercek merkezi (blok taban noktasi sekilden uzak olabilir)
(defun ks:merkez (e / mn mx r)
  (setq r (vl-catch-all-apply
            'vla-getboundingbox
            (list (vlax-ename->vla-object e) 'mn 'mx)))
  (if (vl-catch-all-error-p r)
    nil
    (progn
      (setq mn (vlax-safearray->list mn) mx (vlax-safearray->list mx))
      (list (/ (+ (car mn) (car mx)) 2.0)
            (/ (+ (cadr mn) (cadr mx)) 2.0)))))

;; Nokta cokgenin icinde mi
(defun ks:icinde (p pts / a c x y)
  (setq x (car p) y (cadr p) a (last pts))
  (foreach b pts
    (if (and (not (eq (> (cadr a) y) (> (cadr b) y)))
             (< x (+ (car a)
                     (/ (* (- (car b) (car a)) (- y (cadr a)))
                        (- (cadr b) (cadr a))))))
      (setq c (not c)))
    (setq a b))
  c)

(defun ks:ekle (k al / x)
  (if (setq x (assoc k al))
    (subst (cons k (1+ (cdr x))) x al)
    (cons (cons k 1) al)))

(defun ks:adet (k al / x)
  (if (setq x (assoc k al)) (cdr x) 0))

;; L1, L2, ... L10 dogal siralama
(defun ks:no (k)
  (if (wcmatch (strcase k) "L#*") (atoi (substr k 2)) 1000))

(defun ks:sirala (l)
  (vl-sort l
    '(lambda (a b)
       (if (= (ks:no a) (ks:no b)) (< a b) (< (ks:no a) (ks:no b))))))

;; Bir bolgenin kit kuralini uygular, (satir . adet) listesi dondurur.
;; Supheli kitler ks-sup listesine eklenir. oge = (ad tur merkez ename)
(defun ks:say (ogeler / arm al alinan en enu d dx dy l2k sen k)
  (foreach o ogeler (if (= (cadr o) "A") (setq arm (cons o arm))))
  (foreach o ogeler
    (if (= (cadr o) "K")
      (progn
        (setq en nil enu nil)
        (foreach a arm
          (setq dx (abs (- (car (caddr a)) (car (caddr o))))
                dy (abs (- (cadr (caddr a)) (cadr (caddr o)))))
          (if (and (<= dx *ks-mesafe*) (<= dy *ks-mesafe*))
            (progn
              (setq d (sqrt (+ (* dx dx) (* dy dy))))
              (if (and (<= d *ks-mesafe*)
                       (or (null enu) (< d enu))
                       (not (member (cadddr a) alinan)))
                (setq en a enu d)))))
        (if en
          (setq alinan (cons (cadddr en) alinan))
          (setq ks-sup (cons (cadddr o) ks-sup))))))
  (setq l2k 0 sen 0)
  (foreach o ogeler
    (cond
      ((= (cadr o) "A")
       (setq k (car o))
       (if (member (cadddr o) alinan)
         (if (wcmatch (strcase k) "L2-*,L2 *")
           (setq k (strcat k " SENSORLU KITLI") l2k (1+ l2k))
           (setq k (strcat k " KITLI"))))
       (setq al (ks:ekle k al)))
      ((= (cadr o) "E")
       (if (wcmatch (strcase (car o)) "VARLIK SENS*") (setq sen (1+ sen)))
       (setq al (ks:ekle (car o) al)))))
  (if (> sen 0)
    (setq al (cons (cons "VARLIK SENSORU (L2 KITLI HARIC)" (- sen l2k)) al)))
  al)

(defun ks:dikdortgen (p q)
  (mapcar '(lambda (v) (trans v 1 0))
          (list (list (car p) (cadr p) 0.0)
                (list (car q) (cadr p) 0.0)
                (list (car q) (cadr q) 0.0)
                (list (car p) (cadr q) 0.0))))

(defun c:KESIFL (/ *error* ks-cache ks-kat ks-sup ss i n e d ad tur m oge gizli
                  bozuk bolge p q pts ad2 carp done icerik say satir f dosya
                  top disi cak ss2 v)

  (defun *error* (msg)
    (if f (close f))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*")))
      (princ (strcat "\nHata: " msg)))
    (princ))

  ;; 1) Bloklari topla
  (princ "\nBloklar okunuyor...")
  (setq ss (ssget "_X" '((0 . "INSERT") (410 . "Model"))))
  (setq i 0 n (if ss (sslength ss) 0) gizli 0 bozuk 0)
  (while (< i n)
    (setq e (ssname ss i) d (entget e) ad (ks:bname e d) i (1+ i))
    (setq tur (cond
                ((wcmatch (strcase ad) *ks-kit*) "K")
                ((wcmatch (strcase ad) *ks-arm*) "A")
                ((wcmatch (strcase ad) *ks-ek*) "E")))
    (if tur
      (cond
        ((ks:gizli (cdr (assoc 8 d))) (setq gizli (1+ gizli)))
        ((setq m (ks:merkez e)) (setq oge (cons (list ad tur m e) oge)))
        (t (setq bozuk (1+ bozuk))))))
  (princ (strcat "\n" (itoa (length oge)) " armatur/kit/ek blok bulundu."))
  (if (> gizli 0)
    (princ (strcat "\n" (itoa gizli) " blok kapali/donuk katmanda, sayilmadi.")))
  (if (> bozuk 0)
    (princ (strcat "\nDIKKAT: " (itoa bozuk) " blogun siniri okunamadi, sayilmadi.")))

  ;; 2) Bolgeler
  (while (and oge (not done))
    (setq pts nil)
    (initget "Cokgen Geri Bitir")
    (setq p (getpoint (strcat "\n" (itoa (1+ (length bolge)))
                              ". bolgenin ilk kosesi [Cokgen/Geri/Bitir] <Bitir>: ")))
    (cond
      ((or (null p) (equal p "Bitir")) (setq done t))
      ((equal p "Geri")
       (if bolge
         (progn
           (princ (strcat "\nSilindi: " (car (car bolge))))
           (setq bolge (cdr bolge)))
         (princ "\nSilinecek bolge yok.")))
      ((equal p "Cokgen")
       (setq q (getpoint "\nIlk nokta: "))
       (while q
         (setq pts (cons (trans q 1 0) pts))
         (setq q (getpoint q "\nSonraki nokta <Kapat>: ")))
       (if (< (length pts) 3)
         (progn (setq pts nil) (princ "\nEn az 3 nokta gerekli."))))
      (t
       (if (setq q (getcorner p "\nKarsi kose: "))
         (setq pts (ks:dikdortgen p q)))))
    (if pts
      (progn
        (setq icerik (vl-remove-if-not '(lambda (o) (ks:icinde (caddr o) pts)) oge))
        (princ (strcat "\nBu bolgede " (itoa (length icerik)) " blok var."))
        (setq ad2 (getstring t (strcat "\nBolge adi <BOLGE " (itoa (1+ (length bolge))) ">: ")))
        (if (= ad2 "") (setq ad2 (strcat "BOLGE " (itoa (1+ (length bolge))))))
        (initget 6)
        (setq carp (getint "\nKat carpani <1>: "))
        (if (null carp) (setq carp 1))
        (setq bolge (cons (list ad2 carp pts icerik) bolge)))))
  (setq bolge (reverse bolge))

  ;; 3) Say ve yaz
  (if bolge
    (progn
      (setq say (mapcar '(lambda (b) (ks:say (cadddr b))) bolge))
      (foreach al say
        (foreach x al
          (if (not (member (car x) satir)) (setq satir (cons (car x) satir)))))
      (setq satir (ks:sirala satir))

      ;; Bolge disi ve cakisma denetimi
      (setq disi 0 cak 0)
      (foreach o oge
        (setq v 0)
        (foreach b bolge (if (ks:icinde (caddr o) (caddr b)) (setq v (1+ v))))
        (cond ((= v 0) (setq disi (1+ disi)))
              ((> v 1) (setq cak (1+ cak)))))

      (setq dosya (getfiled "Kesif dosyasi"
                    (strcat (getvar "DWGPREFIX")
                            (vl-filename-base (getvar "DWGNAME")) "_KESIF.csv")
                    "csv" 1))
      (if (and dosya (setq f (open dosya "w")))
        (progn
          (write-line
            (strcat "POZ"
                    (apply 'strcat
                      (mapcar '(lambda (b) (strcat ";" (car b) " x" (itoa (cadr b)))) bolge))
                    ";TOPLAM") f)
          (foreach s satir
            (setq top 0)
            (write-line
              (strcat s
                      (apply 'strcat
                        (mapcar '(lambda (b al / a)
                                   (setq a (ks:adet s al) top (+ top (* a (cadr b))))
                                   (strcat ";" (itoa a)))
                                bolge say))
                      ";" (itoa top)) f))
          (close f)
          (setq f nil)
          (princ (strcat "\nYazildi: " dosya))
          (startapp "explorer.exe" (strcat "\"" dosya "\"")))
        (princ "\nDosya yazilmadi (iptal ya da dosya Excel'de acik)."))

      (princ (strcat "\nBolge disinda kalan blok: " (itoa disi) " (lejant dahil)"))
      (if (> cak 0)
        (princ (strcat "\nDIKKAT: " (itoa cak) " blok birden fazla bolgede, cift sayildi!")))
      (if ks-sup
        (progn
          (setq ss2 (ssadd))
          (foreach k ks-sup (ssadd k ss2))
          (sssetfirst nil ss2)
          (princ (strcat "\nDIKKAT: " (itoa (sslength ss2))
                         " kit armature baglanamadi, ekranda secili.")))
        (princ "\nTum kitler armature baglandi."))))
  (princ))

(princ "\nKESIF yuklendi. Komut: KESIFL")
(princ)
