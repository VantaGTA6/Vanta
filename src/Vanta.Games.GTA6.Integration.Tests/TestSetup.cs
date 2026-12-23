using System;
using System.Runtime.CompilerServices;
using Xunit;

// Integration fixtures temporarily replace process-wide TOC/material providers.
// Parallel collections can cache archives under the wrong provider.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Vanta.Games.GTA6.Integration.Tests;

static class TestSetup
{
    /// <summary>
    /// Os testes de TOC, carving e fiação esperam o provedor de TOC original: a árvore pelo índice da referencia
    /// (padrão no app) fica desligada aqui e é testada à parte (BlenderExportTests.ArchiveIndexTree_*).
    /// </summary>
    [ModuleInitializer]
    internal static void Init() => Environment.SetEnvironmentVariable("VANTA_GTA6_INDEX_TREE", "0");
}
