#nullable enable
using System;
using System.Collections.Generic;
using Xbim.Common.Geometry;

namespace Xbim.ModelGeometry.Scene
{
    /// <summary>
    /// A curve placed by a product, as a polyline in the model's placement frame and length units.
    /// </summary>
    /// <remarks>
    /// One instance is created per placement: a curve that several products share through an
    /// <c>IfcMappedItem</c> produces one instance per product, each with its own <see cref="Vertices"/>.
    /// </remarks>
    public sealed class XbimCurveInstance
    {
        public XbimCurveInstance(int productLabel, int representationItemLabel, int contextLabel, string representationIdentifier, bool is3D, IReadOnlyList<XbimPoint3D> vertices)
        {
            ProductLabel = productLabel;
            RepresentationItemLabel = representationItemLabel;
            ContextLabel = contextLabel;
            RepresentationIdentifier = representationIdentifier ?? string.Empty;
            Is3D = is3D;
            Vertices = vertices ?? throw new ArgumentNullException(nameof(vertices));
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

        /// <summary>
        /// The <c>RepresentationIdentifier</c> of the product's own representation, e.g. <c>Axis</c>, <c>FootPrint</c>,
        /// <c>Annotation</c> or <c>Body</c>; empty when the representation has none.
        /// </summary>
        public string RepresentationIdentifier { get; }

        /// <summary>
        /// <c>true</c> when every source coordinate of the curve has a Z value.
        /// <c>false</c> for 2D curves: their Z is 0 in the local coordinate system, so the height in
        /// <see cref="Vertices"/> comes from the product placement (and any mapping transform), not from the design.
        /// </summary>
        public bool Is3D { get; }

        /// <summary>
        /// The curve's vertices with product placement and any mapping transforms applied,
        /// in model length units (see <c>IModel.ModelFactors.LengthToMetresConversionFactor</c>).
        /// </summary>
        public IReadOnlyList<XbimPoint3D> Vertices { get; }
    }
}
