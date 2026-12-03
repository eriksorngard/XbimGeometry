namespace Xbim.Geometry.Engine.Tests;

using Microsoft.Extensions.Logging;
using System;
using System.IO;
using Xbim.Geometry.Abstractions;
using Xbim.Ifc;
using Xbim.ModelGeometry.Scene;
using Xunit;

/// <summary>
/// Runs curve and point extraction on customer files kept on the local Desktop.
/// </summary>
/// <remarks>
/// The files are not licensed for the open source repository, so this test lives on the
/// 'polyline' branch only and must not be part of an upstream pull request.
/// </remarks>
public class CustomerFileCurvesAndPointsTests
{
    private readonly ILoggerFactory _loggerFactory;

    public CustomerFileCurvesAndPointsTests(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    [Theory]
    ////[InlineData("Stømner.ifc", 3, 0)]
    ////[InlineData("StikkrenneTestAH.ifc", 1, 0)]
    [InlineData("C_OMS_FM_GEN_DRE_1100_Sporv prosjektert anlegg.ifc", 23, 6)]
    ////[InlineData("P7_V32_f_c-veg_Vegmodeller-ifc4x3.ifc", 286, 0)]
    ////[InlineData("ARK_Kiwi Sandved_Rev11.ifc", 316, 0)]
    public void GetCurvesAndPoints_FromModel_CountsAreAsExpected(string fileName, int expectedCurveCount, int expectedPointCount)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), fileName);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 4, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var model = IfcStore.Open(stream, IO.StorageType.Ifc, IO.XbimModelType.MemoryModel);
        var context = new Xbim3DModelContext(model, _loggerFactory, XGeometryEngineVersion.V6);

        Assert.True(context.CreateContext(adjustWcs: false, generateBREPs: false));
        var result = context.CreateCurvesAndPoints(adjustWcs: false);

        Assert.Equal(expectedCurveCount, result.Curves.Count);
        Assert.Equal(expectedPointCount, result.Points.Count);
    }
}
