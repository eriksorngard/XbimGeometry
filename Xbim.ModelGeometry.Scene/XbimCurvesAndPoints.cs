#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Xbim.ModelGeometry.Scene
{
    /// <summary>
    /// The curves and points found in a model's product representations,
    /// as returned by <see cref="Xbim3DModelContext.CreateCurvesAndPoints(bool)"/>.
    /// </summary>
    /// <remarks>
    /// Coordinates are in model length units, like the shape geometries and instances created by
    /// <see cref="Xbim3DModelContext.CreateContext()"/>; no unit conversion is applied.
    /// </remarks>
    public sealed class XbimCurvesAndPoints
    {
        private readonly ILookup<int, XbimCurveInstance> _curvesByProduct;
        private readonly ILookup<int, XbimPointInstance> _pointsByProduct;

        public XbimCurvesAndPoints(IReadOnlyList<XbimCurveInstance> curves, IReadOnlyList<XbimPointInstance> points)
        {
            Curves = curves ?? throw new ArgumentNullException(nameof(curves));
            Points = points ?? throw new ArgumentNullException(nameof(points));
            _curvesByProduct = curves.ToLookup(c => c.ProductLabel);
            _pointsByProduct = points.ToLookup(p => p.ProductLabel);
        }

        /// <summary>An empty result.</summary>
        public static XbimCurvesAndPoints Empty { get; } =
            new XbimCurvesAndPoints(Array.Empty<XbimCurveInstance>(), Array.Empty<XbimPointInstance>());

        /// <summary>All curve placements, in the order the products were visited.</summary>
        public IReadOnlyList<XbimCurveInstance> Curves { get; }

        /// <summary>All point placements, in the order the products were visited.</summary>
        public IReadOnlyList<XbimPointInstance> Points { get; }

        /// <summary>Gets the curves placed by the given product; empty when it has none.</summary>
        public IEnumerable<XbimCurveInstance> CurvesOf(int productLabel) => _curvesByProduct[productLabel];

        /// <summary>Gets the points placed by the given product; empty when it has none.</summary>
        public IEnumerable<XbimPointInstance> PointsOf(int productLabel) => _pointsByProduct[productLabel];
    }
}
