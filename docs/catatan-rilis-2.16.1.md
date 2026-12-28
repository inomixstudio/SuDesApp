# SuDesApp 2.16.1 — 1 Desember 2026

Rilis ini adalah tambalan kecil untuk halaman **Catatan Rilis**. Tidak ada
perubahan basis data, template surat, atau alur pembuatan surat.

## Catatan Rilis

- **Halaman selalu mulai dari versi terbaru.** Setelah seluruh riwayat dimuat dan
  halaman digulir ke bawah, kembali ke halaman ini sempat menampilkan potongan
  kartu lama meski ringkasan sudah berkata "3 dari 44 versi — yang terbaru di
  atas". View halaman memang di-cache agar tidak dibangun ulang, tetapi posisi
  `ScrollViewer` ikut terbawa. Kini posisi gulir di-reset ketika ViewModel baru
  dipasang dan saat halaman dimuat kembali.
- **Identitas aplikasi hanya dicetak sekali.** Sebelumnya status bar menampilkan
  versi di teks kiri sekaligus di chip identitas kanan. Teks kiri kini menjadi
  label halaman "Riwayat rilis aplikasi"; chip kanan tetap satu-satunya pemilik
  nama dan versi. Duplikasi yang sama di halaman Dokumentasi ikut dihapus.
- **Kartu versi tidak lagi berpura-pura bisa diklik.** Kursor tangan, efek
  angkat, border aksen, dan bayangan interaktif dihapus karena kartu tidak
  membuka apa pun. Header Catatan Rilis juga memakai ikon Catatan Rilis yang
  sama dengan sidebar, bukan ikon Pembaruan.

## Uji

`CatatanRilisPerilakuTests` menjaga perilaku yang sebelumnya hanya diuji lewat
bentuk teks:

- halaman dibuka dengan tiga kartu dan ringkasan `3 dari 44`;
- setiap klik menambah tiga kartu sampai `44 dari 44`, lalu tombol berhenti;
- hanya kartu teratas yang memiliki `IsLatest`;
- halaman yang di-cache kembali ke posisi gulir atas setelah ViewModel baru
  dipasang, meski sebelumnya digulir sampai bawah.

Gerbang lama `CatatanRilisSelarasTests` tetap memastikan kartu teratas sama
dengan `AssemblyVersion` dan setiap dokumen rilis memiliki kartu.

## Cara memasang

| Versi terpasang | Yang dipakai | Unduhan |
|---|---|---|
| 2.16.0 | installer penuh 2.16.1 | sesuai kanal rilis |
| 2.15.2 atau lebih lama | installer penuh 2.16.1 | sesuai kanal rilis |

Data desa (`desa.db`, `Templates`, hasil PDF, `appsettings.json`) tidak ditimpa
saat pemasangan versi baru.
