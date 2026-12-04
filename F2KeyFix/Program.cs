using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;

namespace F2KeyFix;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_EXTENDED = 0x01;
    private const uint LLKHF_INJECTED = 0x10;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const ushort VK_F2 = 0x71;

    private readonly LowLevelKeyboardProc _hookProc;
    private IntPtr _hookHandle = IntPtr.Zero;
    private volatile bool _detecting;
    private volatile bool _enabled;
    private KeyBinding? _binding;

    private readonly Label _bindingLabel;
    private readonly Label _statusLabel;
    private readonly Label _hintLabel;
    private readonly Button _detectButton;
    private readonly Button _onButton;
    private readonly Button _offButton;

    private static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "F2KeyFix",
        "settings.json");

    public MainForm()
    {
        _hookProc = HookCallback;

        Text = "F2 Key Fix";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 460);
        MinimumSize = new Size(560, 460);
        MaximumSize = new Size(560, 460);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Color.FromArgb(244, 245, 247);
        Font = new Font("Segoe UI", 9F);

        var title = new Label
        {
            Text = "F2 Key Fix",
            Location = new Point(24, 18),
            Size = new Size(500, 38),
            Font = new Font("Segoe UI", 22F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 34, 40)
        };

        var subtitle = new Label
        {
            Text = "Use F2 to rename files without holding the Fn key.",
            Location = new Point(26, 61),
            Size = new Size(500, 24),
            ForeColor = Color.FromArgb(85, 91, 100)
        };

        var panel = new Panel
        {
            Location = new Point(24, 103),
            Size = new Size(512, 300),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };

        var featureTitle = new Label
        {
            Text = "Standard F2 key",
            Location = new Point(20, 17),
            Size = new Size(460, 28),
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.FromArgb(35, 39, 45)
        };

        var description = new Label
        {
            Text = "The app detects the key signal your laptop sends for F2, then translates that signal into a normal F2 keystroke.",
            Location = new Point(20, 52),
            Size = new Size(465, 48),
            ForeColor = Color.FromArgb(80, 86, 95)
        };

        var bindingTitle = new Label
        {
            Text = "Detected input",
            Location = new Point(20, 111),
            Size = new Size(460, 20),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(45, 50, 57)
        };

        _bindingLabel = new Label
        {
            Text = "Not configured",
            Location = new Point(20, 135),
            Size = new Size(460, 25),
            ForeColor = Color.FromArgb(80, 86, 95)
        };

        _detectButton = new Button
        {
            Text = "Detect F2 key",
            Location = new Point(20, 169),
            Size = new Size(145, 34),
            UseVisualStyleBackColor = true
        };
        _detectButton.Click += (_, _) => ToggleDetection();

        _hintLabel = new Label
        {
            Text = "Click Detect, then press F2 without holding Fn.",
            Location = new Point(20, 211),
            Size = new Size(465, 34),
            ForeColor = Color.FromArgb(95, 101, 110)
        };

        _statusLabel = new Label
        {
            Text = "Status: OFF",
            Location = new Point(20, 245),
            Size = new Size(200, 24),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(70, 76, 84)
        };

        _onButton = new Button
        {
            Text = "ON",
            Location = new Point(20, 268),
            Size = new Size(100, 30),
            UseVisualStyleBackColor = true
        };
        _onButton.Click += (_, _) => EnableMapping();

        _offButton = new Button
        {
            Text = "OFF",
            Location = new Point(130, 268),
            Size = new Size(100, 30),
            UseVisualStyleBackColor = true
        };
        _offButton.Click += (_, _) => DisableMapping();

        panel.Controls.AddRange(new Control[]
        {
            featureTitle, description, bindingTitle, _bindingLabel,
            _detectButton, _hintLabel, _statusLabel, _onButton, _offButton
        });

        var footer = new Label
        {
            Text = "Keep this app running while the feature is ON. You can minimize it.",
            Location = new Point(25, 416),
            Size = new Size(510, 22),
            ForeColor = Color.FromArgb(105, 111, 120)
        };

        Controls.AddRange(new Control[] { title, subtitle, panel, footer });

        LoadSettings();
        UpdateUi();
    }

    private void ToggleDetection()
    {
        if (_enabled)
            return;

        if (_detecting)
        {
            _detecting = false;
            UninstallHook();
            _hintLabel.Text = "Detection cancelled.";
            UpdateUi();
            return;
        }

        if (!InstallHook())
        {
            ShowHookError();
            return;
        }

        _detecting = true;
        _hintLabel.Text = "Waiting for input... Press F2 without holding Fn.";
        UpdateUi();
    }

    private void EnableMapping()
    {
        if (_binding is null || _enabled)
            return;

        if (!InstallHook())
        {
            ShowHookError();
            return;
        }

        _enabled = true;
        _hintLabel.Text = "F2 remapping is active. Try renaming a file.";
        UpdateUi();
    }

    private void DisableMapping()
    {
        _enabled = false;
        if (!_detecting)
            UninstallHook();

        _hintLabel.Text = "F2 remapping is turned off.";
        UpdateUi();
    }

    private void FinishDetection(KeyBinding binding)
    {
        _detecting = false;
        _binding = binding;
        SaveSettings();
        UninstallHook();

        _hintLabel.Text = "Input saved. Click ON to activate the F2 remapping.";
        UpdateUi();
    }

    private void UpdateUi()
    {
        _bindingLabel.Text = _binding is null
            ? "Not configured"
            : DescribeBinding(_binding);

        _statusLabel.Text = _enabled ? "Status: ON" : "Status: OFF";
        _statusLabel.ForeColor = _enabled
            ? Color.FromArgb(20, 115, 65)
            : Color.FromArgb(70, 76, 84);

        _detectButton.Text = _detecting ? "Cancel detection" : "Detect F2 key";
        _detectButton.Enabled = !_enabled;
        _onButton.Enabled = !_enabled && !_detecting && _binding is not null;
        _offButton.Enabled = _enabled;
    }

    private static string DescribeBinding(KeyBinding binding)
    {
        var key = (Keys)binding.VirtualKey;
        var name = Enum.IsDefined(typeof(Keys), key) ? key.ToString() : "Special key";
        return $"{name}  (VK 0x{binding.VirtualKey:X2}, SC 0x{binding.ScanCode:X2})";
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsFile))
                return;

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile));
            _binding = settings?.Binding;
        }
        catch
        {
            _binding = null;
        }
    }

    private void SaveSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsFile);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var settings = new AppSettings { Binding = _binding };
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(
                settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not save the detected key.\n\n{ex.Message}",
                "F2 Key Fix",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private bool InstallHook()
    {
        if (_hookHandle != IntPtr.Zero)
            return true;

        _hookHandle = SetWindowsHookEx(
            WH_KEYBOARD_LL, _hookProc, GetModuleHandle(null), 0);

        return _hookHandle != IntPtr.Zero;
    }

    private void UninstallHook()
    {
        if (_hookHandle == IntPtr.Zero)
            return;

        UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
    }

    private void ShowHookError()
    {
        var error = Marshal.GetLastWin32Error();
        MessageBox.Show(
            $"Windows could not start keyboard detection (error {error}).",
            "F2 Key Fix",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var message = wParam.ToInt32();
            var isDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            var isUp = message == WM_KEYUP || message == WM_SYSKEYUP;

            if (isDown || isUp)
            {
                var key = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

                if ((key.Flags & LLKHF_INJECTED) == 0)
                {
                    if (_detecting && isDown && !IsModifier(key.VirtualKey))
                    {
                        var captured = new KeyBinding
                        {
                            VirtualKey = key.VirtualKey,
                            ScanCode = key.ScanCode,
                            Extended = (key.Flags & LLKHF_EXTENDED) != 0
                        };

                        SafeBeginInvoke(() => FinishDetection(captured));
                        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                    }

                    if (_enabled && _binding is not null && Matches(_binding, key))
                    {
                        SendF2(isUp);
                        return new IntPtr(1);
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static bool IsModifier(uint virtualKey)
    {
        return virtualKey is 0x10 or 0x11 or 0x12
            or 0x5B or 0x5C
            or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;
    }

    private static bool Matches(KeyBinding binding, KBDLLHOOKSTRUCT key)
    {
        var extended = (key.Flags & LLKHF_EXTENDED) != 0;

        return key.VirtualKey == binding.VirtualKey
            && (binding.ScanCode == 0 || key.ScanCode == binding.ScanCode)
            && binding.Extended == extended;
    }

    private static void SendF2(bool keyUp)
    {
        var input = new INPUT
        {
            Type = INPUT_KEYBOARD,
            Union = new InputUnion
            {
                Keyboard = new KEYBDINPUT
                {
                    VirtualKey = VK_F2,
                    ScanCode = 0,
                    Flags = keyUp ? KEYEVENTF_KEYUP : 0,
                    Time = 0,
                    ExtraInfo = UIntPtr.Zero
                }
            }
        };

        var inputs = new[] { input };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    private void SafeBeginInvoke(Action action)
    {
        try
        {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // The window may be closing while the keyboard hook is running.
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _enabled = false;
        _detecting = false;
        UninstallHook();
        base.OnFormClosed(e);
    }

    private sealed class AppSettings
    {
        public KeyBinding? Binding { get; set; }
    }

    private sealed class KeyBinding
    {
        public uint VirtualKey { get; set; }
        public uint ScanCode { get; set; }
        public bool Extended { get; set; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public InputUnion Union;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
        [FieldOffset(0)] public MOUSEINPUT Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, INPUT[] inputs, int inputSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}