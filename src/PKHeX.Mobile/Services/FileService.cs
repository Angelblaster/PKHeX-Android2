using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace PKHeX.Mobile.Services;

/// <summary>
/// 파일 선택/저장, 클립보드. 안드로이드에서는 SAF(문서 선택기)로 동작합니다.
/// </summary>
public sealed class FileService
{
    public TopLevel? Top { get; set; }

    public sealed record OpenedFile(byte[] Data, string Name, IStorageFile File);

    public async Task<OpenedFile?> OpenAsync(string title)
    {
        if (Top?.StorageProvider is not { CanOpen: true } sp)
            return null;
        var files = await sp.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, AllowMultiple = false });
        if (files.Count == 0)
            return null;
        var f = files[0];
        await using var s = await f.OpenReadAsync();
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        return new OpenedFile(ms.ToArray(), f.Name, f);
    }

    public async Task<OpenedFile?> OpenImageAsync(string title)
    {
        if (Top?.StorageProvider is not { CanOpen: true } sp)
            return null;
        var files = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [FilePickerFileTypes.ImageAll],
        });
        if (files.Count == 0)
            return null;
        var f = files[0];
        await using var s = await f.OpenReadAsync();
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms);
        return new OpenedFile(ms.ToArray(), f.Name, f);
    }

    public static async Task WriteAsync(IStorageFile file, ReadOnlyMemory<byte> data)
    {
        await using var s = await file.OpenWriteAsync();
        try
        {
            if (s.CanSeek)
                s.SetLength(0);
        }
        catch (System.NotSupportedException)
        {
            // 안드로이드 SAF 스트림은 이미 'wt'(덮어쓰기) 모드라 무시해도 됨
        }
        await s.WriteAsync(data);
        await s.FlushAsync();
    }

    public async Task<IStorageFile?> SaveAsAsync(string title, string suggestedName, ReadOnlyMemory<byte> data)
    {
        if (Top?.StorageProvider is not { CanSave: true } sp)
            return null;
        var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            ShowOverwritePrompt = true,
        });
        if (file is null)
            return null;
        await WriteAsync(file, data);
        return file;
    }

    public async Task SetClipboardAsync(string text)
    {
        if (Top?.Clipboard is { } cb)
            await cb.SetTextAsync(text);
    }

    public async Task<string?> GetClipboardAsync()
    {
        if (Top?.Clipboard is { } cb)
            return await cb.TryGetTextAsync();
        return null;
    }
}
