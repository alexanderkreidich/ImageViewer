using System.Runtime.InteropServices;

namespace ImageViewer.Core.Imaging;

/// <summary>
/// Неуправляемый буфер пикселей в формате BGRA, 8 бит на канал, с предумноженной прозрачностью.
/// </summary>
public interface IPixelBuffer : IDisposable
{
    int Width { get; }

    int Height { get; }

    /// <summary>Длина строки в байтах.</summary>
    int Stride { get; }

    nint Address { get; }
}

/// <summary>
/// Создаёт буферы для декодера. Графический интерфейс подставляет свою фабрику, чтобы декодер
/// писал сразу в память растра на экране и пиксели не хранились дважды.
/// </summary>
public interface IPixelBufferFactory
{
    IPixelBuffer Create(int width, int height, bool hasAlpha);
}

/// <summary>Буфер в обычной неуправляемой памяти. Подходит для консоли, веба и тестов.</summary>
public sealed unsafe class NativePixelBuffer : IPixelBuffer
{
    private void* _memory;

    public NativePixelBuffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _memory = NativeMemory.Alloc((nuint)Stride * (nuint)height);
    }

    ~NativePixelBuffer() => Free();

    public int Width { get; }

    public int Height { get; }

    public int Stride => Width * 4;

    public nint Address => (nint)_memory;

    public void Dispose()
    {
        Free();
        GC.SuppressFinalize(this);
    }

    private void Free()
    {
        NativeMemory.Free(_memory);
        _memory = null;
    }
}

public sealed class NativePixelBufferFactory : IPixelBufferFactory
{
    public IPixelBuffer Create(int width, int height, bool hasAlpha) => new NativePixelBuffer(width, height);
}
