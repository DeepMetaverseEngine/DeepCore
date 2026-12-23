using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DeepCore.IO
{
    // ReplaceFileW can leave an orphan ~RF*.TMP when a reader has mapped
    // the old table, even without a backup argument. A POSIX rename lets
    // that reader finish on the original bytes without an extra file name.
    internal static class WindowsTablePublish
    {
        private const int FileRenameInfoEx = 22;
        private const uint DeleteAccess = 0x10000;
        private const uint OpenExisting = 3;
        private const int ReplaceIfExists = 1, PosixSemantics = 2;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
            IntPtr security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file,
            int informationClass, byte[] information, uint length);

        public static bool TryRename(string staged, string destination)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return false;
            using var handle = CreateFileW(staged, DeleteAccess, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (handle.IsInvalid) throw Failure(Marshal.GetLastWin32Error(), staged);

            // FILE_RENAME_INFO has a DWORD followed by a pointer-aligned
            // null RootDirectory, a DWORD byte count and the UTF-16 path.
            byte[] name = Encoding.Unicode.GetBytes(destination);
            int lengthOffset = 2 * IntPtr.Size;
            byte[] info = new byte[lengthOffset + 4 + name.Length + 2];
            BitConverter.GetBytes(ReplaceIfExists | PosixSemantics).CopyTo(info, 0);
            BitConverter.GetBytes(name.Length).CopyTo(info, lengthOffset);
            name.CopyTo(info, lengthOffset + 4);
            if (SetFileInformationByHandle(handle, FileRenameInfoEx, info, (uint)info.Length)) return true;
            int error = Marshal.GetLastWin32Error();
            // Older Windows versions and some volumes lack FileRenameInfoEx.
            if (error is 1 or 50 or 87) return false;
            throw Failure(error, destination);
        }

        private static IOException Failure(int code, string file) =>
            new IOException($"{file}: {new Win32Exception(code).Message}", unchecked((int)0x80070000) | code);
    }
}
