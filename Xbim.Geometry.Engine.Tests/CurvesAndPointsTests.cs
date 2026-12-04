using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using Xbim.Common.Geometry;
using Xbim.Geometry.Abstractions;
using Xbim.IO.Memory;
using Xbim.ModelGeometry.Scene;
using Xunit;

namespace Xbim.Geometry.Engine.Tests
{
    public class CurvesAndPointsTests
    {
        private const int Precision = 9;
        private readonly ILoggerFactory _loggerFactory;

        public CurvesAndPointsTests(ILoggerFactory loggerFactory)
        {
            _loggerFactory = loggerFactory;
        }

        [Fact]
        public void Polylines_and_points_in_curve_sets_and_plain_representations_are_placed()
        {
            var result = Extract(@"TestFiles\CurvesAndPoints\PolylineInCurveSet.ifc");

            // Placement: local (x,y,z) -> world (100-y, 200+x, 10+z)
            Assert.Equal(2, result.Curves.Count);
            AssertPoints(Curve(result, 41).Vertices, (100, 200, 10), (100, 201, 10), (99, 201, 11));
            AssertPoints(Curve(result, 45).Vertices, (100, 200, 10), (100, 202, 10)); // 2D: Z = 0 before placement

            Assert.Equal(2, result.Points.Count);
            AssertPoint(Point(result, 48).Point, (95, 205, 15));
            AssertPoint(Point(result, 50).Point, (96, 203, 10)); // from a 'Point' representation

            Assert.True(Curve(result, 41).Is3D);
            Assert.False(Curve(result, 45).Is3D);
            Assert.True(Point(result, 48).Is3D);
            Assert.False(Point(result, 50).Is3D);

            Assert.Equal("Annotation", Curve(result, 41).RepresentationIdentifier);
            Assert.Equal("Annotation", Curve(result, 45).RepresentationIdentifier);
            Assert.Equal("Annotation", Point(result, 48).RepresentationIdentifier);
            Assert.Equal("Reference", Point(result, 50).RepresentationIdentifier);

            Assert.All(result.Curves, c => Assert.Equal(20, c.ProductLabel));
            Assert.All(result.Curves, c => Assert.Equal(10, c.ContextLabel));
            Assert.Equal(2, result.CurvesOf(20).Count());
            Assert.Empty(result.CurvesOf(999));
        }

        [Fact]
        public void Mapped_polyline_shared_by_several_products_gives_one_curve_per_product()
        {
            var result = Extract(@"TestFiles\CurvesAndPoints\MappedPolylines.ifc");

            // Polyline #23 is used by products A, B and C (C through a nested map); #44 by D.
            Assert.Equal(3, result.Curves.Count(c => c.RepresentationItemLabel == 23));

            AssertPoints(Single(result.CurvesOf(100)).Vertices, (0, 0, 5), (1, 0, 5), (1, 2, 5));
            AssertPoints(Single(result.CurvesOf(200)).Vertices, (1003, 0, 0), (1003, 1, 0), (1001, 1, 0));
            AssertPoints(Single(result.CurvesOf(300)).Vertices, (0, 100, 7), (1, 100, 7), (1, 102, 7));

            Assert.Equal(3, result.Points.Count);
            AssertPoint(Single(result.PointsOf(100)).Point, (0, 0, 6));
            AssertPoint(Single(result.PointsOf(200)).Point, (1003, 0, 1));
            AssertPoint(Single(result.PointsOf(300)).Point, (0, 100, 8));
        }

        [Fact]
        public void Mapped_2D_polyline_uses_the_2D_non_uniform_transformation_operator()
        {
            var result = Extract(@"TestFiles\CurvesAndPoints\MappedPolylines.ifc");

            // x axis (0,1) scaled by 2, y axis (-1,0) scaled by 3, moved by (5,5)
            var curve = Single(result.CurvesOf(400));
            Assert.Equal(44, curve.RepresentationItemLabel);
            Assert.False(curve.Is3D); // the 3D mapping and placement do not make a 2D curve 3D
            Assert.All(result.Curves.Where(c => c.RepresentationItemLabel == 23), c => Assert.True(c.Is3D));
            AssertPoints(curve.Vertices,(5, 5, 0), (5, 7, 0), (2, 7, 0));
        }

        [Fact]
        public void Indexed_poly_curves_with_line_segments_are_read_and_arcs_are_skipped()
        {
            var result = Extract(@"TestFiles\CurvesAndPoints\IndexedPolyCurve.ifc");

            // Placement: + (10,20,30)
            Assert.Equal(2, result.Curves.Count);
            AssertPoints(Curve(result, 30).Vertices, (10, 20, 30), (11, 20, 30), (11, 21, 31));
            AssertPoints(Curve(result, 40).Vertices, (10, 21, 30), (11, 21, 30), (10, 20, 30));
            Assert.DoesNotContain(result.Curves, c => c.RepresentationItemLabel == 50);

            Assert.True(Curve(result, 30).Is3D);  // IfcCartesianPointList3D
            Assert.False(Curve(result, 40).Is3D); // IfcCartesianPointList2D
        }

        [Fact]
        public void Unsupported_curves_are_logged_at_Trace_and_only_3D_ones_are_summarised_at_Debug()
        {
            var logs = new List<(LogLevel Level, string Message)>();
            using var loggerFactory = LoggerFactory.Create(builder => builder
                .SetMinimumLevel(LogLevel.Trace)
                .AddProvider(new CapturingLoggerProvider(logs)));
            using var model = MemoryModel.OpenRead(@"TestFiles\CurvesAndPoints\UnsupportedCurves.ifc");
            var context = new Xbim3DModelContext(model, loggerFactory, XGeometryEngineVersion.V6);

            var result = context.CreateCurvesAndPoints(adjustWcs: false);

            Assert.Empty(result.Curves);
            var debug = Assert.Single(logs, log => log.Level == LogLevel.Debug && log.Message.StartsWith("Skipped"));
            Assert.Equal("Skipped 2 unsupported 3D curves: IfcCircle (1), IfcIndexedPolyCurve with arc segments (1)", debug.Message);

            var trace = logs.Where(log => log.Level == LogLevel.Trace && log.Message.StartsWith("Skipping unsupported")).Select(log => log.Message).ToList();
            Assert.Equal(4, trace.Count);
            Assert.Contains("Skipping unsupported 3D curve IfcCircle #30 in product #20", trace);
            Assert.Contains("Skipping unsupported 2D curve IfcTrimmedCurve #40 in product #20", trace);
            Assert.Contains("Skipping unsupported 2D curve IfcCompositeCurve #50 in product #20", trace);
            Assert.Contains("Skipping unsupported 3D curve IfcIndexedPolyCurve with arc segments #60 in product #20", trace);
        }

        [Fact]
        public void CreateCurvesAndPoints_does_not_change_CreateContext()
        {
            using var model = MemoryModel.OpenRead(@"TestFiles\CurvesAndPoints\MappedPolylines.ifc");
            var context = new Xbim3DModelContext(model, _loggerFactory, XGeometryEngineVersion.V6);

            var curves = context.CreateCurvesAndPoints(adjustWcs: false);

            Assert.True(context.CreateContext());
            Assert.Equal(4, curves.Curves.Count);
        }

        private XbimCurvesAndPoints Extract(string path)
        {
            using var model = MemoryModel.OpenRead(path);
            var context = new Xbim3DModelContext(model, _loggerFactory, XGeometryEngineVersion.V6);
            return context.CreateCurvesAndPoints(adjustWcs: false);
        }

        private static XbimCurveInstance Curve(XbimCurvesAndPoints result, int itemLabel) =>
            Assert.Single(result.Curves, c => c.RepresentationItemLabel == itemLabel);

        private static XbimPointInstance Point(XbimCurvesAndPoints result, int itemLabel) =>
            Assert.Single(result.Points, p => p.RepresentationItemLabel == itemLabel);

        private static T Single<T>(IEnumerable<T> items) => Assert.Single(items);

        private static void AssertPoints(IReadOnlyList<XbimPoint3D> actual, params (double X, double Y, double Z)[] expected)
        {
            Assert.Equal(expected.Length, actual.Count);
            for (var i = 0; i < expected.Length; i++)
                AssertPoint(actual[i], expected[i]);
        }

        private static void AssertPoint(XbimPoint3D actual, (double X, double Y, double Z) expected)
        {
            Assert.Equal(expected.X, actual.X, Precision);
            Assert.Equal(expected.Y, actual.Y, Precision);
            Assert.Equal(expected.Z, actual.Z, Precision);
        }

        private sealed class CapturingLoggerProvider : ILoggerProvider
        {
            private readonly List<(LogLevel Level, string Message)> _logs;

            public CapturingLoggerProvider(List<(LogLevel Level, string Message)> logs) => _logs = logs;

            public ILogger CreateLogger(string categoryName) => new CapturingLogger(_logs);

            public void Dispose()
            {
            }

            private sealed class CapturingLogger : ILogger
            {
                private readonly List<(LogLevel Level, string Message)> _logs;

                public CapturingLogger(List<(LogLevel Level, string Message)> logs) => _logs = logs;

                public IDisposable? BeginScope<TState>(TState state)
                    where TState : notnull => null;

                public bool IsEnabled(LogLevel logLevel) => true;

                public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                {
                    lock (_logs)
                        _logs.Add((logLevel, formatter(state, exception)));
                }
            }
        }
    }
}
