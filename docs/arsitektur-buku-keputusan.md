# Arsitektur Buku SK / Peraturan

Dokumen ini mencatat batas tanggung jawab yang dipakai halaman **Buku SK / Peraturan**
(`KeputusanView`) dan formulir tambah/editnya (`InputKeputusanView`). Tujuannya
agar perubahan berikutnya menambah perilaku di pemilik yang tepat, bukan
menduplikasi aturan di beberapa berkas.

## KeputusanViewModel — keadaan halaman

- Pemilik jenis aktif (`SK` / `PERDES` / `PERKADES`), filter tahun, pencarian,
  daftar baris, KPI, dan status muat.
- `JenisKeputusan` adalah satu sumber jenis aktif; judul, keadaan kosong, dan
  sorotan tab diturunkan darinya. `SetJenisAsync` menormalkan jenis,
  mengumumkan `JenisBerubah` (dipakai sidebar), lalu memuat ulang tampilan
  tanpa membaca ulang seluruh tabel. Judul dan pesan kosong membedakan arsip
  yang memang kosong (per jenis, aksi **Tambah**) dari filter yang tidak
  menemukan baris (aksi **Bersihkan filter** lewat `BersihkanFilterCommand`,
  yang mengosongkan pencarian dan tahun sekaligus). Halaman tidak menulis
  ulang pesan itu di XAML; `EmptyStateView` hanya menampilkan properti VM.
- `FilterRows` adalah satu-satunya tempat baris tampilan dibangun. Setiap
  `KeputusanRow` menerima ketersediaan berkas saat dibuat; properti itu tidak
  diubah setelahnya.
- KPI `JumlahLampiranTersedia` menghitung berkas yang benar-benar ada, bukan
  nama berkas yang tercatat. Label UI: **LAMPIRAN TERSEDIA**.
- `CetakAsync` memakai factory pratinjau tiga argumen dengan aksi kembali agar
  tombol Batal di pratinjau mengembalikan pengguna ke halaman arsip yang sama,
  bukan ke Beranda.

## KeputusanRow — proyeksi baris

`KeputusanRow` hanya memproyeksikan `DataKeputusan` untuk grid: nomor, tanggal,
tentang, keterangan, ekstensi, `BerkasTersedia`, dan `BerkasHilang` (tercatat
punya lampiran tetapi berkasnya tidak ada). Tidak menyimpan aturan bisnis atau
melakukan I/O.

## InputKeputusanViewModel — keadaan formulir

Formulir dipecah per tanggung jawab:

| Berkas | Tanggung jawab |
|---|---|
| `InputKeputusanViewModel.cs` | keadaan inti, properti, perintah, validasi kolom, label jenis |
| `.Inisialisasi.cs` | memuat data/naskah awal dan menetapkan titik awal perubahan |
| `.Berkas.cs` | memilih/membuka Word atau PDF, peringatan berkas diabaikan |
| `.Naskah.cs` | halaman naskah, proyeksi `AmbilNaskah()` |
| `.Lampiran.cs` | transaksi berkas arsip dan penerbitan PDF naskah |
| `.Simpan.cs` | orkestrasi simpan DB/berkas dan umpan balik |
| `.Perubahan.cs` | snapshot, deteksi perubahan, konfirmasi Batal |
| `.Pratinjau.cs` | pratinjau PDF halaman naskah |

### Satu pemilik kebijakan sumber berkas

`NaskahMenjadiBerkasArsip` (`IsPerdes && HasNaskah`) adalah satu-satunya
penentu apakah PDF naskah menggantikan berkas lampiran yang dipilih. Picker
Word/PDF dan `SaveAsync` memakai properti ini; jangan menulis ulang syarat
`IsPerdes && HasNaskah` di jalur baru. Bila naskah dan lampiran baru sama-sama
ada, `SaveAsync` meminta konfirmasi agar lampiran tidak hilang diam-diam.
Lampiran yang tercatat tetapi hilang menawarkan jalan langsung ke formulir Edit
dari tombol Buka.

### Satu transaksi penulisan berkas

`GantiBerkasArsipAsync(destPath, tulis)` menulis ke berkas sementara di folder
yang sama, lalu `File.Move(..., overwrite: true)`. Lampiran Word/PDF dan PDF
naskah memakai jalur ini. Kegagalan tidak menghapus berkas lama, dan berkas
sementara dibersihkan di `finally`.

`SaveAsync` adalah pemilik umpan balik kegagalan penyimpanan berkas. Helper
penyimpanan melempar galat; jangan menangkapnya lagi di helper agar pesan
pengguna tidak tampil dua kali.

## Aliran data

1. Repository memuat `DataKeputusan`; `FilterRows` membangun baris beserta
   ketersediaan berkas; UI membaca `Rows` dan KPI.
2. Formulir mengubah keadaan lokal; `Perubahan.cs` membandingkannya dengan
   snapshot awal saat Batal.
3. Simpan memvalidasi kolom (aturan di `InputKeputusanViewModel.cs`), menulis
   baris DB, lalu mengganti berkas arsip lewat `Lampiran.cs`. PDF naskah dibuat
   sebelum baris ditulis.
4. Jenis aktif diumumkan lewat `JenisBerubah`; sidebar menandai rute yang sama.

Perubahan bentuk berikutnya sebaiknya menambah tes perilaku di
`SuDesApp.Tests` dan menjalankan build serta tes fokus secara berurutan
(bukan paralel) karena keduanya memakai artefak XAML yang sama.
