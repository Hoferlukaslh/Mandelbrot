using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;

namespace MandelbrotAvalonia;

internal class MandelbrotRenderer
{
    private const int MAX_ITERATION = 100;

    public int? MaxIterationCount { get; set; } = MAX_ITERATION;
    public int IterationCount { get; private set; } = 0;

    public void Render(WriteableBitmap bitmap, double xMin, double xMax, double yMin, double yMax, int iterationCount, int threadCount = 1)
    {
        int width = bitmap.PixelSize.Width;
        int height = bitmap.PixelSize.Height;

        if (width <= 0 || height <= 0) return;

        int[] pixels = new int[width * height];

        int maxIterationCount = iterationCount == 0 ? ComputeMaxIterationCount(xMin, xMax, yMin, yMax) : iterationCount;
        IterationCount = maxIterationCount;

        // Boucle parallèle pour exploiter le multithreading
        Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = threadCount }, y =>
        {
            for (int x = 0; x < width; x++)
            {
                double a = xMin + (xMax - xMin) * x / width;
                double b = yMin + (yMax - yMin) * y / height;

                int iterations = ComputeMandelbrot(a, b, maxIterationCount);
                pixels[y * width + x] = GetColor(iterations, maxIterationCount);
            }
        });

        // Écriture des pixels dans la mémoire du WriteableBitmap
        using (var lockedFramebuffer = bitmap.Lock())
        {
            Marshal.Copy(pixels, 0, lockedFramebuffer.Address, pixels.Length);
        }
    }

    private int ComputeMandelbrot(double x, double y, int maxIter)
    {
        double z_r = x;
        double z_i = y;

        int iteration = 0;
        while (iteration < maxIter)
        {
            double tmp = z_r;
            z_r = z_r * z_r - z_i * z_i + x;
            z_i = 2 * tmp * z_i + y;

            if (z_r * z_r + z_i * z_i > 4) break;

            iteration++;
        }
        return iteration;
    }

    private int GetColor(int iterations, int maxIter)
    {
        if (iterations == maxIter)
            return unchecked((int)0xFF000000); 

        float ratio = (float)iterations / maxIter;
        ratio = Math.Clamp(ratio, 0.0f, 1.0f);

        float courbe = (float)Math.Sqrt(ratio);

        return unchecked((int)(0xFF000000 | (255 << 16) | ((int)(courbe * 255) << 8)));
    }

    private int ComputeMaxIterationCount(double xMin, double xMax, double yMin, double yMax)
    {
        int iterations = (int)(100 + 1000 * Math.Log10(GetZoomFactor(xMin, xMax, yMin, yMax)));
        
        // On s'assure que le nombre d'itérations ne descend jamais en dessous de 50
        // (cela évite les itérations négatives quand on dézoome beaucoup)
        return Math.Max(50, iterations);
    }

    public static double GetZoomFactor(double xMin, double xMax, double yMin, double yMax)
    {
        return 3.0 / (xMax - xMin);
    }
}