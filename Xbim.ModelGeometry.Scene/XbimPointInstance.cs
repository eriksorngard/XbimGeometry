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

        /// <summary>
        /// The point with product placement and any mapping transforms applied,
        /// in model length units (see <c>IModel.ModelFactors.LengthToMetresConversionFactor</c>).
        /// </summary>
        public XbimPoint3D Point { get; }
    }
}
