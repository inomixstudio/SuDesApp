using System;
using System.Windows;
using System.Windows.Automation.Peers;

namespace SuDesApp.Wpf.Services
{
    /// <summary>
    /// Menyuarakan wilayah live ke pembaca layar.
    /// <para>
    /// <c>AutomationProperties.LiveSetting</c> hanya memberi tahu UIA bahwa elemen
    /// itu wilayah live; ia tidak pernah berbunyi sendiri. Pembaca layar bereaksi
    /// pada event <see cref="AutomationEvents.LiveRegionChanged"/>, jadi setiap
    /// teks baru harus diikuti penaikan event pada peer elemen tersebut.
    /// </para>
    /// </summary>
    internal sealed class PengumumanPembacaLayar
    {
        private readonly Func<UIElement, AutomationPeer?> _buatPeer;
        private readonly Action<AutomationPeer> _kirim;

        public PengumumanPembacaLayar()
            : this(
                elemen => UIElementAutomationPeer.CreatePeerForElement(elemen),
                peer => peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged))
        {
        }

        internal PengumumanPembacaLayar(
            Func<UIElement, AutomationPeer?> buatPeer,
            Action<AutomationPeer> kirim)
        {
            _buatPeer = buatPeer;
            _kirim = kirim;
        }

        /// <summary>
        /// Teks yang dibacakan: judul lalu isi. Pesan kosong tidak boleh
        /// menyisakan titik menggantung yang ikut dibaca.
        /// </summary>
        internal static string Teks(NotificationItem item) =>
            string.IsNullOrWhiteSpace(item.Message)
                ? item.Title
                : $"{item.Title}. {item.Message}";

        public void Umumkan(UIElement? wilayah)
        {
            if (wilayah is null) return;

            var peer = _buatPeer(wilayah);
            if (peer is not null)
            {
                _kirim(peer);
            }
        }
    }
}
