# Tema & Warna

Aplikasi WPF punya sebelas tema (Green, Light, Dark, Blue, Pink, Slate,
HighContrast, plus empat adaptasi preset tema desain populer: Orbit, Ember,
Kanagawa, Blossom) plus **Auto** yang mengikuti mode gelap Windows. Dokumen
ini menjelaskan di mana warna harus ditulis, supaya tidak ada lagi bagian
yang "tidak ikut tema" saat pengguna mengganti tema.

## Tiga lapis warna

| Lapis | Berkas | Isi | Berubah saat tema diganti? |
|---|---|---|---|
| **Palet tetap** | `SuDesApp.Wpf/Themes/PaletTetap.xaml` | Warna yang memang harus begitu: kertas pratinjau, latar QR, tirai modal, warna merek Google, mockup peramban/terminal | ❌ tidak |
| **Tema** | `Themes/{Green,Light,Dark,Blue,Pink,Slate,HighContrast,Orbit,Ember,Kanagawa,Blossom}Theme.xaml` | Warna identitas aplikasi: `PrimaryBrush`, `BackgroundBrush`, `PanelBrush`, `TextBrush`, status (`Success`/`Warning`/`Error`), aksen | ✅ ya, ditukar `ThemeService` |
| **Gaya** | `Themes/ThemeStyles.xaml` + kamus bersama (`NavKiri`, `NotifikasiInline`, `KartuCatatanRilis`) | Ukuran, jarak, template kontrol, gaya halaman | — (memakai dua lapis di atas) |

Urutan muat dituliskan sekali di `PemuatanTema.BerkasDasar` dan dibandingkan
dengan salinan `App.xaml` oleh `DaftarKamusDiApp_SamaDenganPemuatanTema`:

1. `PaletTetap.xaml`
2. `ThemeStyles.xaml` (di dalamnya palet dimuat lagi agar kamus ini bisa
   berdiri sendiri)
3. tema aktif (`GreenTheme.xaml` saat mulai)
4. kamus bersama

## Batas tanggung jawab tema

- `Services/ThemeCatalog.cs` memiliki daftar tema yang tidak berubah dan
  metadata tampilannya: nama, label, swatch pemilih, validasi, serta nama
  resource tema yang sesuai. Tambahkan definisi tema satu kali di sini; jangan
  membuat daftar tema kedua di layanan.
- `Services/ThemeService.cs` memiliki pilihan tema pengguna dan siklus hidupnya:
  membaca/menulis `theme.config`, menyelesaikan **Auto** berdasarkan Windows
  (termasuk mengikuti perubahannya saat aplikasi berjalan), mengganti kamus
  aktif aplikasi, dan memberi tahu jendela setelah perubahan. Layanan ini
  `IDisposable`; `App.OnExit` yang melepaskannya.
  Fakta tema diambil dari katalog, bukan disalin ke tabel metadata lain.
- `Themes/PemuatanTema.cs` memiliki pembuatan pack URI absolut (`Alamat`, dipakai
  layanan tema) dan daftar kamus dasar berurutan (`BerkasDasar`). Daftar itu
  adalah teks acuan yang dibandingkan dengan `MergedDictionaries` App.xaml oleh
  `DaftarKamusDiApp_SamaDenganPemuatanTema` — BAML tidak bisa memanggil C#, jadi
  App.xaml menyalinnya dan uji yang menolak perbedaan. Tema aktif tetap disimpan
  dalam koleksi resource aplikasi; nilai `Current` di layanan adalah preferensi
  pilihan (jadi pilihan **Auto** tetap terlihat sebagai pilihan).

Alur data bergerak dari katalog ke pemilih dan layanan. Layanan membaca
preferensi, menentukan tema efektif, lalu memperbarui kamus resource aplikasi.
Tampilan memakai dynamic resource; tampilan tidak memiliki atau menyalin status
tema.

## Aturan menulis warna

1. **Jangan menulis warna literal** (`#RRGGBB`, `White`, `Black`, …) di XAML
   tampilan. Pilih salah satu:
   - warna yang harus ikut tema → kunci dari `*Theme.xaml`;
   - warna yang memang tetap → kunci dari `PaletTetap.xaml`.
2. **Kunci tema wajib `DynamicResource`**, bukan `StaticResource`.
   `StaticResource` disalin sekali saat XAML dimuat, jadi bagian itu tetap
   memakai warna tema lama setelah pengguna menukar tema.
3. **Kunci palet tetap boleh `StaticResource`** di dalam `Themes/…` (palet
   sudah dimuat lebih dulu), dan `DynamicResource` di tampilan.
4. **`Transparent` bukan warna** — boleh dipakai langsung (artinya "tidak
   mengisi").
5. **Jangan membuat kuas dari kode** untuk warna yang harus ikut tema. Ambil
   dari kamus: `TryFindResource("KertasBrush")`, dan sediakan cadangan hanya
   untuk keadaan kamus belum dimuat (mis. alat render).

## Menambah warna baru

- **Ikut tema?** Tambahkan kunci yang sama ke **sebelas** berkas
  `*Theme.xaml` (nama identik, nilai boleh beda). Uji
  `SemuaTema_MendefinisikanKunciYangSama` gagal bila ada tema yang ketinggalan
  — inilah yang mencegah "bagian tertentu terang di tema gelap".
- **Tetap?** Tambahkan ke `PaletTetap.xaml` beserta komentar **mengapa** warna
  itu tidak boleh mengikuti tema. Kalau ragu, masukkan ke tema, bukan ke palet.

## Menambah tema baru

1. Buat `Themes/NamaTheme.xaml` dengan kunci yang sama seperti tema lain.
   Untuk tema adaptasi preset desain (Orbit, Ember, Kanagawa, Blossom),
   jangan tulis tangan: jalankan `py Tools/gen-tema-preset.py` — generator
   itu menulis keempat berkas tema dari palet preset asli dengan kunci yang
   sama persis seperti tema bawaan (termasuk `AppFontFamily`).
   Warna teks sekunder/status dan aksen sidebar TIDAK ditulis tetap: generator
   menggelapkan/menerangkan warna hasil turunan sampai lolos WCAG AA di semua
   permukaan tema (kartu, panel, zebra, chip status, sidebar). Menambah latar
   baru berarti menambahkannya ke daftar `latar` di generator dan ke
   `Tools/check-kontras-wcag.ps1` (daftar tema di alat itu memuat kesebelas
   tema — termasuk keempat preset — sehingga preset tidak lolos dari audit).
2. Tambahkan satu entri ke `Services/ThemeCatalog.cs` dengan nama, label, dan
   warna swatch. `ThemeService` mengambil daftar serta nama resource dari sana,
   lalu `PemuatanTema` membentuk pack URI; jangan menambahkan daftar tema kedua.
3. Uji `SetiapTemaDiLayanan_PunyaBerkasDanSebaliknya` (di
   `TemaKonsistenTests`) memastikan daftar layanan dan berkas tidak berbeda.

## Gerbang CI wajib (setiap pull request)

> **Status:** `Tools/check-kontras-wcag.ps1` **ada** di repo dan dipakai
> sebagai gerbang CI — job **Audit kontras tema (WCAG)** di
> `.github/workflows/ci.yml` menjalankannya pada setiap push ke `master`,
> jadi tema baru yang melanggar paritas kunci atau kontras AA gagal build.
> Yang **belum ada** hanya uji render-per-halaman di bawah.

Yang **sudah ada** sebagai gerbang CI:

| Langkah | Memeriksa | TIDAK menangkap |
|---|---|---|
| Job **Audit kontras tema (WCAG)** di `ci.yml` menjalankan `Tools/check-kontras-wcag.ps1` | pasangan token teks/latar di **berkas tema** (AA; AAA untuk HighContrast) + konsistensi kunci antar sebelas tema | teks yang kehilangan `Foreground` karena `Style` eksplisit, atau warna warisan yang tertimpa gaya implisit |

Rancangan yang **belum diimplementasikan**:

| Langkah rancangan | Memeriksa | TIDAK menangkap |
|---|---|---|
| uji render-per-halaman (mulai dari `JelajahRenderTemaTests`) | teks yang **benar-benar dirender**: setiap `TextBlock` di semua halaman × sebelas tema diukur terhadap latar efektifnya | pasangan token yang belum dipakai halaman mana pun |

Bila nanti diimplementasikan, langkah itu sebaiknya **terpisah** dari
`build-test` supaya punya nama status sendiri, dan ditandai sebagai
*required status check* di **Settings → Branches → Branch protection rules**.
Workflow tidak bisa memaksa branch protection karena itu pengaturan repo,
bukan berkas.

## Penjaga otomatis

Yang **sudah ada** dan dijalankan pada setiap `dotnet test`:

| Berkas | Uji |
|---|---|
| `SuDesApp.Tests/UI/TemaKonsistenTests.cs` | `SemuaTema_MendefinisikanKunciYangSama`, `SetiapTemaDiLayanan_PunyaBerkasDanSebaliknya`, `Tampilan_TidakMemakaiWarnaLiteral`, `KunciMilikTema_TidakDirujukDenganStaticResource` |
| `SuDesApp.Tests/UI/UkuranHurufStandarTests.cs` | `Literal_FontSize_seluruhnya_di_skala_baku` |

Tabel di bawah adalah **rancangan cakupan**; yang sudah diimplementasikan
hanya baris `SemuaTema_MendefinisikanKunciYangSama`,
`SetiapTemaDiLayanan_PunyaBerkasDanSebaliknya`, `Tampilan_TidakMemakaiWarnaLiteral`,
`KunciMilikTema_TidakDirujukDenganStaticResource`, `DaftarKamusDiApp_SamaDenganPemuatanTema`,
seluruh `PemilihTemaTests`, dan `UkuranHurufStandarTests`.
`JelajahRenderTemaTests`, `FontAntarmukaTests`, dan `GayaKpiDanJudulTerpusatTests`
serta baris `TemaKonsistenTests` lainnya belum diimplementasikan.

| Uji | Mencegah |
|---|---|
| `SemuaTema_MendefinisikanKunciYangSama` | tema yang ketinggalan kunci → bagian tampil dengan warna bawaan WPF |
| `SetiapTema_RujukanWarnanyaSendiriLengkap` | salah ketik nama `*Color` di dalam tema |
| `Tampilan_TidakMemakaiWarnaLiteral` | warna literal di XAML tampilan (termasuk bentuk `<Setter Value="#…">`) |
| `KunciWarnaYangDirujuk_TersediaDiTema_AtauPalet` | kunci warna yang dirujuk tetapi tidak pernah didefinisikan |
| `KunciMilikTema_TidakDirujukDenganStaticResource` | kunci tema yang "membeku" pada tema saat dimuat |
| `KunciResourceDiKodeCSharp_Tersedia` | nama kunci salah di `TryFindResource`/`FindResource` |
| `PaletTetap_DimuatSebelumTemaDanStyles` | urutan muat yang membuat palet tertimpa atau tak terbaca |
| `DaftarKamusDiApp_SamaDenganPemuatanTema` | `App.xaml` dan daftar bersama berbeda (uji merender aplikasi yang lain) |
| `SetiapTemaDiLayanan_PunyaBerkasDanSebaliknya` | tema terdaftar tanpa berkas, atau berkas yang tak bisa dipilih |
| `SetiapTema_BisaDimuatTanpaGalatResource` | `StaticResource` salah ketik di dalam tema (baru gagal saat BAML dimuat) |
| `GantiTema_MengubahWarnaTema_TetapiTidakWarnaTetap` | kuas tema yang tidak ikut berganti saat kamus tema ditukar, atau palet yang ikut berubah |
| `JelajahRenderTemaTests.SemuaHalaman_DiSemuaTema_TidakMemakaiChromeBawaanWindows` | kendali chrome yang jatuh ke template bawaan WPF di halaman mana pun — uji jelajah merender semua halaman DataTemplate App.xaml pada sebelas tema (± 10 ribu kendali diperiksa) dan membandingkan identitas template terhadap patokan bawaan |
| `JelajahRenderTemaTests.SemuaHalaman_DiSemuaTema_TeksnyaTerbaca` | teks yang gagal WCAG AA saat DIRENDER — setiap `TextBlock` di semua halaman × sebelas tema diukur terhadap latar efektif di belakangnya (menelusuri Border/Panel/Control), jadi menangkap teks hitam di atas latar gelap, teks putih di atas latar terang, dan warna warisan yang tertimpa gaya implisit — hal yang tidak terlihat oleh pemeriksaan pasangan warna tema |
| `FontAntarmukaTests` | font Google Sans hilang/rusak di resource rakitan, muka Bold asli hilang (faux bold), atau satu tema memakai keluarga font berbeda |
| `UkuranHurufStandarTests` | literal FontSize di luar skala baku (10/11/13/14/15/20/24/28) menyebar ke tampilan — diperiksa dalam tiga bentuk: atribut, `<Setter Property="FontSize" …>`, dan literal C#, di seluruh proyek WPF |
| `GayaKpiDanJudulTerpusatTests` | `KpiValue`, `KpiLabel`, `KpiCard`, `KpiTile`, `KpiIconChip`, `SectionTitle`, atau `HeaderTitle` disalin lagi ke halaman, sehingga rupa KPI/judul antar halaman menyimpang tanpa build gagal |
| `PemilihTemaTests` | baris tema kehilangan titik swatch, dua tema punya swatch yang sama (termasuk **Auto**), tanda centang tema aktif tidak ikut berpindah bila tema diganti dari jalur lain, ejaan besar/kecil di `theme.config` jatuh ke tema salah, atau **Auto** berhenti mengikuti mode gelap Windows |

## Kendali yang tidak punya gaya implisit di WPF

Beberapa kendali tetap memakai chrome Aero2 walau properti `Background`,
`Foreground`, dan `BorderBrush` sudah disetel, karena template bawaan mereka
yang menggambar warna sendiri. Dua di antaranya sudah ditangani di
`ThemeStyles.xaml`:

| Kendali | Gejala di tema gelap | Penanganan |
|---|---|---|
| `ListView` + `GridView` (tabel halaman IDM & APBDES) | kepala kolom bergradien perak dengan teks hitam, baris memakai `#042271` dan sorotan seleksi biru Windows | gaya `ListView`, `ListViewItem`, dan `GridViewColumnHeader` bergaya tema (termasuk `PART_HeaderGripper`) |
| `DatePicker` / `DatePickerTextBox` | kotak tanggal bergradien putih berbingkai perak, tombol kalender berupa chip terang | template tema penuh; `PART_TextBox`, `PART_Button`, `PART_Popup`, `PART_ContentHost`, dan `PART_Watermark` dipertahankan |

Keduanya memakai template tema penuh, jadi warna diambil dari tema dan ikut
berganti saat tema ditukar di runtime. Belum ada uji render otomatis yang
menjaganya (lihat rancangan di atas).

**Kepala kolom `DataGrid`** juga memakai latar `PanelBrush` + `TextBrush`,
seperti kepala kolom `GridView` — bukan `PrimaryBrush` + teks putih. Alasannya:
gaya implisit `TextBlock` (`Foreground = TextBrush`) menang atas `Foreground`
yang diwariskan kepala kolom, jadi teks putih di kepala berwarna berubah menjadi
warna teks tema; di tema terang hasilnya hitam di atas biru tua, di preset
seperti Orbit/Ember putih di atas primary setengah gelap (3,5–3,8:1). Latar
netral membuat warna kepala tidak lagi bergantung pada palet aksen dan aman di
semua tema. Hover memakai `AccentSubtleBrush`, bukan `AccentBrush`, karena teks
kepala tetap `TextBrush`.

Beberapa kasus serupa sudah diperbaiki: gaya lokal tanpa `BasedOn` (tombol
kepala kolom `TabelKepala` di kedua halaman register, kotak cari `RiwayatView`,
`ProgressBar` impor `WargaView`), kotak isian editable ComboBox yang `Style`-nya
di-set nol, dan `Expander` tanpa template. Kendali
wadah polos (`ScrollViewer`, `ListBox`, `ListView`, `TabControl`, `DataGrid`,
`GridSplitter`, …) sengaja tidak ikut diperiksa: template bawaannya hanya
Border/penyaji dengan `TemplateBinding`, jadi warna tema tetap tembus dan
chrome terlihat justru dari bagian yang digayakan.

## Gerak: tombol, kartu, accordion

Animasi antarmuka sengaja dibatasi pada tiga hal — tombol, kartu yang bisa
dibuka, dan accordion sidebar. Pindah halaman TIDAK dianimasikan: dengan satu
`ContentHost`, memudar dari opacity 0 selalu menyisakan satu frame kosong
(konten baru belum sempat render), dan itulah "kedip" yang terlihat saat
mengklik menu. Cross-fade sejati butuh dua host konten; belum dibuat.

| Kelas | Peran |
|---|---|
| `Controls/TekananHalus.cs` | sorot/tekan/angkat tombol. Menyalakan dua lapisan di dalam template tombol (`SorotLapis`, `TekanLapis`) plus `Kulit` untuk angkat & skala, jadi teks tidak ikut memudar seperti pada `Opacity` tombol lama. `KuasSorot` memungkinkan tiap gaya tombol memakai warna sorotnya sendiri tanpa menyalin template. |
| `Controls/KartuHalus.cs` | angkat–tekan–memantul untuk kartu yang benar-benar membuka sesuatu (`PintasanCard` Beranda, `KartuTemplateItem`, `KartuVersi` catatan rilis, `TautanKartu` About). Tidak dipasang di `CardStyle`/`KpiCardStyle`: kartu panel dan baris daftar yang hanya menampilkan data tidak boleh menjanjikan aksi. |
| `Controls/PegasEase.cs` | kurva pegas teredam (`1 − e^(−d·t)·cos(2π·f·t)`), puncak ≈1,20 lalu mengendap; ujungnya presisi 0 dan 1 supaya `HoldEnd` tidak meninggalkan tombol 0,5% lebih besar. Dipakai lepas tombol, lepas kartu, chevron & geser isi accordion. |
| `Controls/TransformAman.cs` | penjaga dua hal, lihat di bawah. |

Semua durasi diambil dari `KecepatanAnimasiPrefs` (`SuDesApp.Core/Utilities/KecepatanAnimasi.cs`)
sehingga ikut pilihan kecepatan pengguna, dan dilompati bila Windows meminta
mengurangi animasi (`SystemParameters.ClientAreaAnimation`). Yang dianimasikan
hanya `Opacity` dan `RenderTransform` — tidak ada `Margin`/`Height`/`Width` —
jadi tidak pernah memicu layout pass dan tidak menggeser tetangga.

Kecuali satu: tinggi isi accordion (`MaxHeight`). Karena memang itu cara
accordion membuka, dan konsekuensinya harus dijaga dua hal di
`MainWindow.AnimasikanAccordion`:

- **`Completed` animasi bukan tempat menaruh kebenaran.** Clock animasi WPF
  hanya maju bila jendela sempat dirender. Pada jendela yang tertutup atau
  belum divisualkan, callback tidak datang dan isi grup dapat tertinggal di
  tinggi animasi. Karena itu keadaan akhir dipasang oleh `DispatcherTimer`,
  bukan `Completed`; finalisasi dijaga nomor generasi agar gerakan lama tidak
  menimpa arah terbaru.
- **Isi yang tumbuh ke bawah ikut digulir.** `JadwalkanGulirIsi` menunda satu
  putaran layout (`DispatcherPriority.Loaded`) — di frame callback tinggi baru
  belum terukur, dan pada jalur tanpa animasi `ActualHeight` masih 0 — lalu
  `GulirIsiKeDalamView` menggeser ScrollViewer sidebar sebatas
  `HitungGeserIsi`: cukup untuk menarik dasar isi ke dalam viewport, tidak
  pernah mendorong header grup keluar dari atas. Menu Tema berada paling
  bawah sidebar, jadi tanpa ini membukanya tampak seperti tidak terjadi apa-apa.
  Dijaga `AkordeonSidebarTests.IsiGrup_yangTerpotongDiBawahViewport_ikutDigulir`
  (pohon visual sungguhan) dan `AturanGeserMenjagaHeaderTetapTerlihat`.

Tombol dan kartu interaktif juga memiliki cincin fokus keyboard beraksen agar
navigasi Tab terlihat jelas. Hover kartu yang memang membuka sesuatu memakai
`BayanganKartuInteraktif` yang sedikit lebih dalam; jangan pasang ke kartu panel,
KPI, atau baris data yang tidak melakukan aksi. Bayangan tersebut tetap statis
(tidak dianimasikan), sementara perubahan warna dan angkat kartu mengikuti
aturan gerak di atas.

Dua jebakan yang sudah dibayar mahal:

1. **`RenderTransform` default WPF bukan `null`**, melainkan `MatrixTransform`
   identity. Penjaga "jangan timpa transform milik XAML" yang ditulis
   `!= null` selalu benar, sehingga lift kartu dan skala tekan tombol mati
   diam-diam — tanpa galat, tanpa pesan. Gunakan
   `TransformAman.TanpaTransformSendiri`. Dijaga
   `AnimasiKartuTombolTests.RenderTransform_awal_bukan_null_jadi_jangan_pakai_cek_null`.
2. **Mengangkat kartu menyisakan pita kosong setinggi jarak angkat di tepi
   bawahnya.** Kursor yang berhenti di pita itu keluar-masuk terus dan kartunya
   bergetar. `MouseLeave` di dalam pita diabaikan
   (`TransformAman.KursorMasihDiZonaAngkat`), tetapi hanya pada sisi bawah—keluar
   dari sisi atas/kiri/kanan tetap harus mengembalikan elemen ke posisi normal.
   Batas zona dijaga `AnimasiKartuTombolTests.ZonaAngkat_hanya_memperluas_batas_bawah_tidak_mengunci_hover_di_atas`.

Animasi sidebar dan accordion juga harus aman saat pengguna membalik arah gerakan
sebelum selesai: callback animasi yang kedaluwarsa tidak boleh mengunci lebar/tinggi
atau menyembunyikan konten setelah dibuka kembali. Host accordion tetap terlihat
selama gerak menutup, lalu dibersihkan ke keadaan dasar setelah selesai. Trigger
`IsExpanded` → `ExpandSite` Visible di `AccordionTemplate` wajib ada: host yang
`Collapsed` tidak pernah mewujudkan isinya, sedangkan `AnimasikanAccordion`
mencari `AccordionContent` di pohon visual — tanpa trigger itu akordeon "terbuka"
tetapi daftar anaknya tidak pernah muncul, tanpa galat apa pun. Dijaga
`AkordeonSidebarTests`. Jika
Windows meminta mengurangi animasi, sidebar dan accordion langsung memakai keadaan
akhir tanpa menunggu clock animasi.

## Font antarmuka & skala ukuran huruf

- **Font**: Google Sans — font yang sama dengan yang dipakai antarmuka
  modern. Berkas `SuDesApp.Wpf/Fonts/GoogleSans.ttc` (subset latin,
  SIL OFL 1.1, `Fonts/OFL.txt` ikut ditanam) berisi dua muka asli: Regular
  (400) dan Bold (700), dirakit oleh `Tools/embed-google-sans.py` dari subset
  WOFF2 font aslinya. Semua tema mendefinisikan
  `AppFontFamily` = rantai `GoogleSans.ttc#Google Sans, Segoe UI Variable,
  Segoe UI` (cadangan bila glyph tidak tercakup subset); MainWindow dan
  LoginWindow memakainya lewat `DynamicResource`.
- **Skala ukuran huruf baku** (diadaptasi dari skala tipografi antarmuka modern):
  10 (caption), 11 (label), 13 (body kecil), 14 (pesan/kontrol), 15 (judul
  kecil), 20 (judul), 24 (angka besar), 28 (tampilan). Nilai di atas 28
  hanya untuk emoji/piagam, nilai di bawah 5 untuk pemisah hairline.
  Skrip `Tools/standarkan-ukuran-huruf.py` men-standard-kan literal lama;
  uji `UkuranHurufStandarTests` menjaga agar tidak ada ukuran baru di luar
  skala (11.5, 12.5, 13.5, dst. dilarang).

  Nilai yang ditulis di dalam Style — `<Setter Property="FontSize" Value="12"/>`
  — dulu lolos dari penjaga karena hanya bentuk atribut yang dibaca, sehingga
  satu halaman bisa memakai hierarki huruf yang berbeda dari halaman lain
  tanpa ada uji yang gagal. Sejak audit 2026-10-19 penjaga membaca ketiga
  bentuk itu di **seluruh** `SuDesApp.Wpf` (termasuk `App.xaml` dan jendela di
  root), bukan daftar folder tetap; skrip standariser juga menulis ulang
  bentuk Setter. 34 nilai di 11 berkas (12 / 12.5 / 11.5 / 10.5 / 16 / 17 /
  22) dipetakan ke skala dengan skrip yang sama.

### Gaya KPI & judul section: satu kamus

Gaya yang dipakai lebih dari satu halaman tinggal di
[`ThemeStyles.xaml`](../SuDesApp.Wpf/Themes/ThemeStyles.xaml), bukan di
`UserControl.Resources` masing-masing halaman:

| Gaya | Dipakai | Catatan |
|---|---|---|
| `KpiLabel` / `KpiValue` | Daftar Hadir, Langganan | label 11 bold + membungkus; angka 15 semibold + membungkus |
| `KpiCard` / `KpiTile` | Daftar Hadir / Langganan | kartu berbayang di atas latar halaman; petak datar di dalam kartu |
| `KpiIconChip` | KPI & kepala section kedua halaman | chip 36×36, sudut 8, latar aksen lembut |
| `RadiusTombol` (12) / `RadiusTombolIkon` (10) | template `Button`, `IconButton`, `CalendarNavButton`, tombol tutup LoginWindow, tombol aksi MainWindow | satu sumber untuk "seberapa bulat" tombol. Tiga Border di template Button (luar, lapisan sorot, lapisan tekan) WAJIB memakai nilai yang sama — kalau tidak, saat hover sudut lapisan keluar dari bentuk tombol dan itu cuma kelihatan di mata, bukan di galat. `RadiusKontrol` (8) untuk kotak isian/combobox supaya aksi lebih bulat daripada kolom isian. Dijaga `RadiusTombolTests` |
| `SectionTitle` | halaman data, Tentang Aplikasi, Panduan Awal | 14 bold, membungkus, sejajar tengah |
| `SectionTitleLarge` | Langganan | turunan `SectionTitle` dengan 15 |
| `HeaderTitle` / `HeaderSubtitle` | seluruh kepala halaman | judul 20 SemiBold (baris 26) supaya jelas di atas `SectionTitle` 13; subtitle 13. `MaxWidth` pada subtitle WAJIB disertai `HorizontalAlignment="Left"` — tanpa itu WPF mengiset teks ke tengah header. Dijaga `HeaderHalamanTests` |

Alasannya nyata: sebelum penyatuan, Daftar Hadir memakai angka **Bold** tanpa
membungkus sementara Langganan memakai **SemiBold** dengan margin, dan
`SectionTitle` disalin di tiga berkas. Perbedaan sekecil itu tidak pernah
gagal saat dibangun, tetapi membuat dua halaman terlihat berasal dari aplikasi
berbeda. Uji `GayaKpiDanJudulTerpusatTests` yang menolak salinan lokal baru
untuk kesembilan kunci itu, sekaligus memastikan halaman yang dulu menyalin
memang memakai versi bersama (bukan berhenti memakai gayanya), BELUM
diimplementasikan — yang ada sekarang cuma kesepakatan di tabel di atas.

`FormSectionTitle` (128 pemakaian di form input) tetap ada sebagai nama lama,
tetapi kini hanya turunan `SectionTitle` — bukan definisi kedua yang bisa
menyimpang.

## Pemilih tema visual

Menu **Tema** di sidebar (akordeon di bagian BANTUAN) memakai pemilih tema
visual: setiap baris tema menampilkan titik swatch warna aksen
paletnya (`ThemeCatalog.GetSwatchBrush`), nama tema, dan tanda centang di ujung
kanan untuk tema yang sedang aktif. Barisnya dibangun oleh
`FeatureNavigationViewModel` dan centangnya digerakkan
oleh `NavItem.IsTemaAktif` + `NavItem.StatusAksesibilitas`.

Dua aturan yang dulu dilanggar diam-diam:

- **Satu pemilik penanda aktif.** Centang tidak boleh ditulis hanya di jalur
  klik menu. `FeatureNavigationViewModel` melanggan event
  `ThemeService.TemaBerubah` dan memanggil `PerbaruiPenandaTema()` dari sana,
  jadi tema yang datang dari `Restore()`, pemilih halaman lain, atau pengguna
  Windows yang berpindah mode tetap memberi centang pada satu baris. Sebelum
  ini, aplikasi yang pulih ke tema **Dark** dari `theme.config` menampilkan
  daftar tema tanpa centang sama sekali, dan pembaca layar tidak melaporkan
  tema mana pun sebagai aktif.
- **Nama tema dinormalisasi.** Nilai dari `theme.config` dibersihkan lewat
  `ThemeCatalog.Canonical()` sebelum diterapkan, sehingga ejaan seperti `dark`
  tetap memilih tema **Dark**.

Karena swatch mewakili tema LAIN, warnanya disimpan sebagai metadata di
`ThemeCatalog` — bukan kunci tema (mengikuti tema aktif justru membuat titik
itu tidak menggambarkan palet yang diwakilinya). **Auto** memakai swatch
terpisah berupa dua bidang terang dan gelap, bukan warna salah satu tema.

## Auto dan mode gelap Windows

**Auto** bukan sekadar "dipetakan saat aplikasi mulai". `ThemeService`
melanggan `Microsoft.Win32.SystemEvents.UserPreferenceChanged` selama preferensi
pengguna masih **Auto**, melempar perhitungannya ke dispatcher aplikasi, lalu
menerapkan tema efektif bila berubah; langganan dilepas saat pengguna memilih
tema tetap. Kategori event tidak disaring; layanan membaca ulang registri dan
tidak mengganti kamus bila tema efektif tidak berubah.

Akar pengaturan yang dibaca: `HKCU\Software\Microsoft\Windows\CurrentVersion\
Themes\Personalize`, nilai `AppsUseLightTheme` (0 = gelap); gagal baca
(diambil sebagai `null`) berarti **Light**. Uji menyuntik pembaca gelap sendiri,
jadi tidak menyentuh registri mesin pengguna.

## Batas yang diketahui

- **Dokumen Markdown** (halaman Dokumentasi) disusun menjadi `FlowDocument`
  saat halaman dibuka. Warna diambil dari tema saat itu; tema yang diganti
  ketika dokumen sedang terbuka baru terlihat setelah dokumen dibuka ulang.
- **Pratinjau PDF** memakai warna kertas tetap (putih) — memang disengaja,
  karena halaman dicetak di kertas putih.
- **Ikon jendela/taskbar** dibuat dari `AccentColor` tema aktif dan dibuat
  ulang saat tema berubah; bila resource belum tersedia, dipakai hijau baku.
- **Cadangan (fallback)** di kode view hanya berlaku bila kamus gagal dimuat
  (mis. alat render tanpa `App.xaml`); pada aplikasi biasa kunci tema selalu
  ditemukan.
- **Uji kontras render** memeriksa halaman yang terdaftar sebagai `DataTemplate`
  di `App.xaml`. Jendela mandiri (login, dialog input/pesan, splash) tidak ikut
  dirender uji itu; warnanya tetap dijaga pemeriksaan pasangan palet dan uji
  tampilan masing-masing.
