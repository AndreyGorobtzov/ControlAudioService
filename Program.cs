
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using System.Diagnostics;


namespace AppVolumeHotkeys
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new HiddenForm());
        }
    }

    public class HiddenForm : Form
    {
        private const int HOTKEY_VOL_UP = 1;
        private const int HOTKEY_VOL_DOWN = 2;
        private const int HOTKEY_MUTE = 3;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_CTRL_ALT_SHIFT_WIN = MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_WIN;


        public HiddenForm()
        {
            // Скрываем окно
            this.WindowState = FormWindowState.Minimized;
            this.ShowInTaskbar = false;

            this.Load += (s, e) =>
            {
                bool ok1 = RegisterHotKey(this.Handle, HOTKEY_VOL_UP, MOD_CTRL_ALT_SHIFT_WIN, (uint)Keys.F9);
                bool ok2 = RegisterHotKey(this.Handle, HOTKEY_VOL_DOWN, MOD_CTRL_ALT_SHIFT_WIN, (uint)Keys.F10);
                bool ok3 = RegisterHotKey(this.Handle, HOTKEY_MUTE, MOD_CTRL_ALT_SHIFT_WIN, (uint)Keys.F11);

                if (!ok1 || !ok2 || !ok3)
                {
                    // Если не удалось зарегистрировать — показываем предупреждение только при проблемах
                    string msg = "Failed to register one or more hotkeys.\n" +
                                 $"VolUp (Ctrl+Shift+F9): {ok1}\n" +
                                 $"VolDown (Ctrl+Shift+F10): {ok2}\n" +
                                 $"Mute (Ctrl+Shift+F11): {ok3}\n" +
                                 "Another application may be using these keys.";
                    MessageBox.Show(msg, "AppVolumeHotkeys", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            this.FormClosing += (s, e) =>
            {
                UnregisterHotKey(this.Handle, HOTKEY_VOL_UP);
                UnregisterHotKey(this.Handle, HOTKEY_VOL_DOWN);
                UnregisterHotKey(this.Handle, HOTKEY_MUTE);
            };
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_HOTKEY = 0x0312;
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                switch (id)
                {
                    case HOTKEY_VOL_UP: AdjustActiveAppVolume(0.05f); break;
                    case HOTKEY_VOL_DOWN: AdjustActiveAppVolume(-0.05f); break;
                    case HOTKEY_MUTE: ToggleMuteActiveApp(); break;
                }
            }
            base.WndProc(ref m);
        }

        // =============== WinAPI ===============
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        // =============== Аудио ===============
        private uint GetActiveWindowProcessId()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(hwnd, out uint pid);
            return pid;
        }

        private void AdjustActiveAppVolume(float delta)
        {
            uint pid = GetActiveWindowProcessId();
            if (pid == 0) return;

            try
            {
                using var deviceEnumerator = new MMDeviceEnumerator();
                var device = deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                var sessions = device.AudioSessionManager.Sessions;

                for (int i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    if (session.GetProcessID == pid)
                    {
                        float current = session.SimpleAudioVolume.Volume;
                        float newVol = Math.Clamp(current + delta, 0f, 1f);
                        session.SimpleAudioVolume.Volume = newVol;
                        break;
                    }
                }
            }
            catch
            {
                // Ошибки (например, нет аудиоустройства) игнорируем, чтобы программа не падала
            }
        }

        private void ToggleMuteActiveApp()
        {
            uint pid = GetActiveWindowProcessId();
            if (pid == 0) return;

            try
            {
                using var deviceEnumerator = new MMDeviceEnumerator();
                var device = deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                var sessions = device.AudioSessionManager.Sessions;

                for (int i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    if (session.GetProcessID == pid)
                    {
                        session.SimpleAudioVolume.Mute = !session.SimpleAudioVolume.Mute;
                        break;
                    }
                }
            }
            catch
            {
                // без ошибок
            }
        }
    }
}