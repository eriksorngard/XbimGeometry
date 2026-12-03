#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Xbim.Common.Geometry;

namespace Xbim.ModelGeometry.Scene
{
    /// <summary>
    /// A curve placed by a product, discretised to a polyline in the model's placement frame.
    /// </summary>
    /// <remarks>
    /// One instance is created per placement: a curve that several products share through an
    /// <c>IfcMappedItem</c> produces one instance per product, each with its own <see cref="Points"/>.
    /// </remarks>
    public sealed class XbimCurveInstance
    {
        public XbimCurveInstance(int productLabel, int representationItemLabel, int contextLabel, IReadOnlyList<XbimPoint3D> points)
        {
            ProductLabel = productLabel;
            RepresentationItemLabel = representationItemLabel;
            ContextLabel = contextLabel;
            Points = points ?? throw new ArgumentNullException(nameof(points));
        }

        /// <summary>Entity label of the <c>IfcProduct</c> that places the curve.</summary>
        public int ProductLabel { get; }

        /// <summary>Entity label of the curve itself, e.g. the <c>IfcPolyline</c> or <c>IfcIndexedPolyCurve</c>.</summary>
        public int RepresentationItemLabel { get; }

        /// <summary>
        /// Entity label of the <c>ContextOfItems</c> of the product's own representation (not of a mapped representation),
        /// or 0 when the representation has no context.
        /// </summary>
        public int ContextLabel { get; }

        /// <summary>The curve's vertices with product placement and any mapping transforms applied.</summary>
        public IReadOnlyList<XbimPoint3D> Points { get; }
    }

    /// <summary>
    /// A point placed by a product, in the model's placement frame.
    /// </summary>
    /// <remarks>
    /// One instance is created per placement: a point that several products share through an
    /// <c>IfcMappedItem</c> produces one instance per product.
    /// </remarks>
    public sealed class XbimPointInstance
    {
        public XbimPointInstance(int productLabel, int representationItemLabel, int contextLabel, XbimPoint3D point)
        {
            ProductLabel = productLabel;
            RepresentationItemLabel = representationItemLabel;
            ContextLabel = contextLabel;
            Point = point;
        }

        /// <summary>Entity label of the <c>IfcProduct</c> that places the point.</summary>
        public int ProductLabel { get; }

        /// <summary>Entity label of the <c>IfcCartesianPoint</c>.</summary>
        public int RepresentationItemLabel { get; }

        /// <summary>
        /// Entity label of the <c>ContextOfItems</c> of the product's own representation (not of a mapped representation),
        /// or 0 when the representation has no context.
        /// </summary>
        public int ContextLabel { get; }

        /// <summary>The point with product placement and any mapping transforms applied.</summary>
        public XbimPoint3D Point { get; }
    }

    /// <summary>
    /// The curves and points found in a model's product representations,
    /// as returned by <see cref="Xbim3DModelContext.CreateCurvesAndPoints(bool)"/>.
    /// </summary>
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
