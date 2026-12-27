# ReverseShot

Show the latest ShareX screenshot first in Windows Explorer with **Name → Ascending**. Inspired by [ShareX #9484](https://github.com/ShareX/ShareX/issues/9484). An independent [ShareX Action](https://getsharex.com/actions) for Windows. No service, network access or ShareX modification.

[中文说明](README.zh-CN.md)

## Connect to ShareX

1. Extract ReverseShot.exe to a permanent location. Use a local NTFS screenshot folder and unique filenames. No installation required.
2. In **Task settings → Actions → Add**, select ReverseShot.exe. Keep the default arguments `"$input"` including quotes. Leave the output extension blank. Enable **Hidden window** and leave **Delete input file** off. Save and enable the action.
3. Enable **Save image to file** and **Perform actions** under **After capture tasks**. Close ReverseShot if open. ShareX starts it once per file. Do not run the standalone watcher in parallel.
4. Take two screenshots. Open the **倒序截图** subfolder of the folder where ShareX saved them. Sort by name ascending. In an empty folder, the second file appears as 999999998.png above 999999999.png. The original paths remain available to ShareX.

## What happens to my files?

The Action creates a **hard link**. Both names point to the same data. In-place edits affect both. Replacing a file can break that association. Removing one name leaves the other accessible, so remove both to clear sensitive images. Do not reuse input names. This does not add a new ShareX filename macro or rename the original.

PNG, JPG, JPEG, WebP, BMP and GIF are recognized by extension. Each folder has its own nine-digit counter, based on the lowest existing number. Deleted numbers can be reused. Concurrent jobs follow action processing order. Nonempty images only. An unsupported filesystem, permissions problem or exhausted counter results in exit code 1. Check `%LOCALAPPDATA%\ReverseShot\last-error.txt` for the last error (may contain a local path). ShareX may still report success. The executable is unsigned.

## Standalone mode

Double-clicking without arguments opens a Chinese GUI. **ShareX 接入说明** displays setup instructions and the executable path. Alternatively choose **选择目录…** then **开始监听** to watch for new files and create independent copies every 850 ms. **打开倒序截图** opens the results. This mode needs extra storage, skips existing files and subfolders and stops on close. It also picks up other apps' images.

## Build and test

On 64-bit Windows with .NET Framework 4.8, run `build.cmd` from the source directory. The system C# compiler builds ReverseShot.exe and test.exe. The tests use a temporary folder on a hard-link capable volume and briefly open the GUI. To exercise the Action manually, run `ReverseShot.exe "C:\Screenshots\example.png"` on an existing sample file. Repeated invocations create additional links.

MIT licensed. No ShareX binaries included.
