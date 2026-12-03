#nullable enable
using Xbim.Common.Geometry;

namespace Xbim.ModelGeometry.Scene
{
    /// <summary>
    /// A point placed by a product, in the model's placement frame and length units.
    /// </summary>
    /// <remarks>
    /// One instance is created per placement: a point that several products share through an
    /// <c>IfcMappedItem</c> produces one instance per product.
    /// </remarks>
    public sealed class XbimPointInstance
    {
        public XbimPointInstance(int productLabel, int representationItemLabel, int contextLabel, string representationIdentifier, bool is3D, XbimPoint3D point)
        {
            ProductLabel = productLabel;
            RepresentationItemLabel = representationItemLabel;
            ContextLabel = contextLabel;
            RepresentationIdentifier = representationIdentifier ?? string.Empty;
            Is3D = is3D;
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

        /// <summary>
        /// The <c>RepresentationIdentifier</c> of the product's own representation, e.g. <c>Annotation</c> or <c>Reference</c>;
        /// empty when the representation has none.
        /// </summary>
        public string RepresentationIdentifier { get; }

        /// <summary>
        /// <c>true</c> when the source point has a Z coordinate.
        /// <c>false</c> for 2D points: their Z is 0 in the local coordinate system, so the height in
        /// <see cref="Point"/> comes from the product placement (and any mapping transform), not from the design.
        /// </summary>
        public bool Is3D { get; }

        /// <summary>
        /// The point with product placement and any mapping transforms applied,
        /// in model length units (see <c>IModel.ModelFactors.LengthToMetresConversionFactor</c>).
        /// </summary>
        public XbimPoint3D Point { get; }
    }
}
