using System;
using System.Collections.Generic;
using AvaloniaCadEditor.Domain.Mesh;

namespace AvaloniaCadEditor.Application.Export;

/// <summary>Arestas que impedem a malha de ser um sólido fechado.</summary>
/// <param name="Open">Usadas por um triângulo só: buraco na malha.</param>
/// <param name="NonManifold">Usadas por mais de dois: volumes que se tocam numa aresta.</param>
public readonly record struct MeshClosure(int Open, int NonManifold)
{
    public bool IsClosed => Open == 0 && NonManifold == 0;
}

/// <summary>
/// Confere se uma malha é fechada, como o fatiador precisa: toda aresta tem de ser usada por exatamente
/// dois triângulos. O tesselador duplica vértices nas arestas entre faces (normais diferentes), então os
/// vértices são soldados pela posição antes de contar.
/// </summary>
public static class MeshClosureCheck
{
    /// <summary>Distância abaixo da qual dois vértices são o mesmo ponto (mm).</summary>
    public const double WeldTolerance = 1e-4;

    /// <summary>Arestas usadas por um número de triângulos diferente de 2.</summary>
    public static MeshClosure Check(TriangleMesh mesh)
    {
        if (mesh.TriangleCount == 0) return default;

        var welded = Weld(mesh);
        var uses = new Dictionary<(int, int), int>();
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            int a = welded[mesh.Indices[t * 3]];
            int b = welded[mesh.Indices[t * 3 + 1]];
            int c = welded[mesh.Indices[t * 3 + 2]];
            if (a == b || b == c || a == c) continue; // triângulo degenerado depois da solda

            Count(uses, a, b);
            Count(uses, b, c);
            Count(uses, c, a);
        }

        int open = 0, nonManifold = 0;
        foreach (int n in uses.Values)
        {
            if (n == 1) open++;
            else if (n > 2) nonManifold++;
        }
        return new MeshClosure(open, nonManifold);
    }

    private static void Count(Dictionary<(int, int), int> uses, int a, int b)
    {
        var key = a < b ? (a, b) : (b, a);
        uses[key] = uses.TryGetValue(key, out int n) ? n + 1 : 1;
    }

    /// <summary>Para cada vértice, o índice do primeiro vértice na mesma posição arredondada.</summary>
    private static int[] Weld(TriangleMesh mesh)
    {
        var map = new int[mesh.VertexCount];
        var byPosition = new Dictionary<(long, long, long), int>();
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            var key = (Quantize(mesh.Positions[v * 3]), Quantize(mesh.Positions[v * 3 + 1]), Quantize(mesh.Positions[v * 3 + 2]));
            if (!byPosition.TryGetValue(key, out int first))
            {
                first = v;
                byPosition[key] = v;
            }
            map[v] = first;
        }
        return map;
    }

    private static long Quantize(float value) => (long)Math.Round(value / WeldTolerance);
}
