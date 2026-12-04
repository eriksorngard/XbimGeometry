#nullable enable
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using Xbim.Common;
using Xbim.Common.Geometry;
using Xbim.Geometry.Engine.Interop;
using Xbim.Ifc4.GeometryResource;
using Xbim.Ifc4.Interfaces;
using Xbim.Ifc4.MeasureResource;
using Xbim.ModelGeometry.Scene.Extensions;

namespace Xbim.ModelGeometry.Scene
{
    /// <summary>
    /// Collects polylines, indexed poly curves (line segments only) and cartesian points from product representations,
    /// placed in the same frame as the shape instances written by <see cref="Xbim3DModelContext.CreateContext()"/>.
    /// </summary>
    /// <remarks>
    /// No geometry engine operations are performed: vertices are read directly from the IFC entities and transformed
    /// by the product placement and any <c>IfcMappedItem</c> transforms, which is why this is fast.
    /// </remarks>
    internal sealed class CurveAndPointExtractor
    {
        /// <summary>
        /// Representation types that can hold curves or points. Representations without a type are skipped.
        /// </summary>
        private static readonly HashSet<string> SupportedRepresentationTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Annotation2D",
            "Curve",
            "Curve2D",
            "Curve3D",
            "GeometricCurveSet",
            "GeometricSet",
            "MappedRepresentation",
            "Point",
        };

        /// <summary>Guards against malformed models where mapped representations refer to each other in a cycle.</summary>
        private const int MaxMappingDepth = 32;

        private readonly IModel _model;
        private readonly IXbimGeometryEngine _engine;
        private readonly ILogger _logger;
        private readonly List<XbimCurveInstance> _curves = new List<XbimCurveInstance>();
        private readonly List<XbimPointInstance> _points = new List<XbimPointInstance>();

        /// <summary>Number of skipped unsupported 3D curves per type, reported once per extraction.</summary>
        private readonly SortedDictionary<string, int> _skipped3DCurves = new SortedDictionary<string, int>(StringComparer.Ordinal);

        public CurveAndPointExtractor(IModel model, IXbimGeometryEngine engine, ILogger logger)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public XbimCurvesAndPoints Extract(bool adjustWcs)
        {
            _curves.Clear();
            _points.Clear();
            _skipped3DCurves.Clear();

            var placementTree = new XbimPlacementTree(_model, _engine, adjustWcs);

            foreach (var product in _model.Instances.OfType<IIfcProduct>())
            {
                var representations = product.Representation?.Representations;
                if (representations == null)
                    continue;

                XbimMatrix3D? placement = null;
                foreach (var representation in representations)
                {
                    if (!IsSupported(representation))
                        continue;

                    placement ??= XbimPlacementTree.GetTransform(product, placementTree, _engine, _logger);
                    var target = new Target(
                        product.EntityLabel,
                        representation.ContextOfItems?.EntityLabel ?? 0,
                        representation.RepresentationIdentifier?.ToString() ?? string.Empty);

                    foreach (var item in representation.Items)
                        CollectItem(target, item, placement.Value, depth: 0);
                }
            }

            if (_skipped3DCurves.Count > 0)
                _logger.LogDebug("Skipped {count} unsupported 3D curves: {curveTypes}",
                    _skipped3DCurves.Values.Sum(),
                    string.Join(", ", _skipped3DCurves.Select(skipped => $"{skipped.Key} ({skipped.Value})")));

            return new XbimCurvesAndPoints(_curves.ToArray(), _points.ToArray());
        }

        private static bool IsSupported(IIfcRepresentation representation) =>
            representation.RepresentationType.HasValue &&
            SupportedRepresentationTypes.Contains(representation.RepresentationType.Value.ToString());

        private void CollectItem(Target target, IIfcRepresentationItem? item, XbimMatrix3D transform, int depth)
        {
            switch (item)
            {
                case null:
                    return;

                case IIfcMappedItem mappedItem:
                    CollectMappedItem(target, mappedItem, transform, depth);
                    return;

                case IIfcGeometricSet geometricSet: // includes IfcGeometricCurveSet
                    foreach (var element in geometricSet.Elements)
                        CollectItem(target, element as IIfcRepresentationItem, transform, depth);
                    return;

                case IIfcPolyline polyline:
                    AddCurve(target, polyline, ReadPolyline(polyline, out var polylineIs3D), polylineIs3D, transform);
                    return;

                case IIfcIndexedPolyCurve indexedPolyCurve:
                    var indexedPoints = ReadIndexedPolyCurve(indexedPolyCurve, out var indexedIs3D, out var hasArcs);
                    if (hasArcs)
                        SkipUnsupportedCurve(target, indexedPolyCurve, "IfcIndexedPolyCurve with arc segments", indexedIs3D);
                    else
                        AddCurve(target, indexedPolyCurve, indexedPoints, indexedIs3D, transform);
                    return;

                case IIfcCartesianPoint cartesianPoint:
                    if (TryReadPoint(cartesianPoint, out var point, out var pointIs3D))
                        _points.Add(new XbimPointInstance(target.ProductLabel, cartesianPoint.EntityLabel, target.ContextLabel,
                            target.RepresentationIdentifier, pointIs3D, XbimPoint3D.Multiply(point, transform)));
                    return;

                case IIfcCurve curve:
                    SkipUnsupportedCurve(target, curve, curve.ExpressType.ExpressName, Is3D(curve));
                    return;

                default:
                    // Solids, surfaces, text and other items are handled elsewhere or have no curve geometry.
                    _logger.LogTrace("Skipping representation item {itemType} #{entityLabel} in product #{productLabel}",
                        item.ExpressType.ExpressName, item.EntityLabel, target.ProductLabel);
                    return;
            }
        }

        private void CollectMappedItem(Target target, IIfcMappedItem mappedItem, XbimMatrix3D transform, int depth)
        {
            var items = mappedItem.MappingSource?.MappedRepresentation?.Items;
            if (items == null)
                return;

            if (depth >= MaxMappingDepth)
            {
                _logger.LogWarning("Mapped item #{entityLabel} in product #{productLabel} is nested more than {maxDepth} levels deep; skipping",
                    mappedItem.EntityLabel, target.ProductLabel, MaxMappingDepth);
                return;
            }

            // Same composition as Xbim3DModelContext.PrepareMapGeometryReferences, so curves line up with the meshes.
            var targetTransform = ToMatrix3D(mappedItem.MappingTarget);
            var originTransform = mappedItem.MappingSource!.MappingOrigin?.ToMatrix3D() ?? XbimMatrix3D.Identity;
            var mapTransform = XbimMatrix3D.Multiply(targetTransform, originTransform);
            var combined = XbimMatrix3D.Multiply(mapTransform, transform);

            foreach (var item in items)
                CollectItem(target, item, combined, depth + 1);
        }

        /// <summary>
        /// Logs each skipped curve at Trace level, and counts the 3D ones for a single Debug summary.
        /// 2D curves are plan geometry (such as a wall axis or a space footprint) whose height comes only from the placement.
        /// </summary>
        private void SkipUnsupportedCurve(Target target, IIfcCurve curve, string curveType, bool is3D)
        {
            _logger.LogTrace("Skipping unsupported {dimension} curve {curveType} #{entityLabel} in product #{productLabel}",
                is3D ? "3D" : "2D", curveType, curve.EntityLabel, target.ProductLabel);

            if (is3D)
                _skipped3DCurves[curveType] = _skipped3DCurves.TryGetValue(curveType, out var count) ? count + 1 : 1;
        }

        /// <summary>
        /// The curve's dimension as IFC derives it, e.g. from the basis curve, the first segment or the position.
        /// A curve whose dimension cannot be derived, as in a malformed model, counts as 3D so it is still reported.
        /// </summary>
        private bool Is3D(IIfcCurve curve)
        {
            try
            {
                return curve.Dim != 2;
            }
            catch (Exception ex)
            {
                _logger.LogTrace(ex, "Could not derive the dimension of {curveType} #{entityLabel}",
                    curve.ExpressType.ExpressName, curve.EntityLabel);
                return true;
            }
        }

        private void AddCurve(Target target, IIfcCurve curve, List<XbimPoint3D>? points, bool is3D, XbimMatrix3D transform)
        {
            if (points == null)
                return;

            if (points.Count < 2)
            {
                _logger.LogDebug("Skipping {curveType} #{entityLabel} in product #{productLabel}: it has fewer than two points",
                    curve.ExpressType.ExpressName, curve.EntityLabel, target.ProductLabel);
                return;
            }

            for (var i = 0; i < points.Count; i++)
                points[i] = XbimPoint3D.Multiply(points[i], transform);

            _curves.Add(new XbimCurveInstance(target.ProductLabel, curve.EntityLabel, target.ContextLabel,
                target.RepresentationIdentifier, is3D, points));
        }

        /// <summary>Reads a polyline; <paramref name="is3D"/> is <c>true</c> only when every point has a Z coordinate.</summary>
        private List<XbimPoint3D>? ReadPolyline(IIfcPolyline polyline, out bool is3D)
        {
            is3D = true;
            var points = new List<XbimPoint3D>(polyline.Points.Count);
            foreach (var cartesianPoint in polyline.Points)
            {
                if (!TryReadPoint(cartesianPoint, out var point, out var pointIs3D))
                    return null;
                is3D &= pointIs3D;
                points.Add(point);
            }
            return points;
        }

        /// <summary>
        /// Reads an <c>IfcIndexedPolyCurve</c> made of straight segments. Curves with arc segments are not supported yet:
        /// they return <c>null</c> with <paramref name="hasArcs"/> set.
        /// <paramref name="is3D"/> is <c>true</c> only when every coordinate has a Z value.
        /// </summary>
        private List<XbimPoint3D>? ReadIndexedPolyCurve(IIfcIndexedPolyCurve curve, out bool is3D, out bool hasArcs)
        {
            is3D = true;
            hasArcs = false;
            var coordinates = curve.Points switch
            {
                IIfcCartesianPointList2D list2D => list2D.CoordList,
                IIfcCartesianPointList3D list3D => list3D.CoordList,
                _ => null,
            };
            if (coordinates == null)
                return null;

            var vertices = new List<XbimPoint3D>(coordinates.Count);
            foreach (var coordinate in coordinates)
            {
                if (coordinate.Count < 2)
                {
                    _logger.LogWarning("Skipping IfcIndexedPolyCurve #{entityLabel}: its point list has a coordinate with fewer than two values", curve.EntityLabel);
                    return null;
                }
                is3D &= coordinate.Count > 2;
                vertices.Add(new XbimPoint3D(coordinate[0], coordinate[1], coordinate.Count > 2 ? (double)coordinate[2] : 0.0));
            }

            // No segments: the curve runs through all points in order.
            if (curve.Segments == null || curve.Segments.Count == 0)
                return vertices;

            var points = new List<XbimPoint3D>();
            var lastIndex = -1;
            foreach (var segment in curve.Segments)
            {
                if (segment is not IfcLineIndex lineIndex)
                {
                    hasArcs = true;
                    return null;
                }

                List<IfcPositiveInteger> indices = lineIndex;
                foreach (var oneBasedIndex in indices)
                {
                    var index = (int)(long)oneBasedIndex - 1;
                    if (index < 0 || index >= vertices.Count)
                    {
                        _logger.LogWarning("Skipping IfcIndexedPolyCurve #{entityLabel}: segment index {index} is outside its {count} points",
                            curve.EntityLabel, index + 1, vertices.Count);
                        return null;
                    }

                    // Consecutive segments share their end and start point; add it once.
                    if (index == lastIndex)
                        continue;

                    points.Add(vertices[index]);
                    lastIndex = index;
                }
            }
            return points;
        }

        private bool TryReadPoint(IIfcCartesianPoint cartesianPoint, out XbimPoint3D point, out bool is3D)
        {
            switch (cartesianPoint.Coordinates.Count)
            {
                case 2:
                    point = new XbimPoint3D(cartesianPoint.X, cartesianPoint.Y, 0.0);
                    is3D = false;
                    return true;
                case 3:
                    point = new XbimPoint3D(cartesianPoint.X, cartesianPoint.Y, cartesianPoint.Z);
                    is3D = true;
                    return true;
                default:
                    _logger.LogWarning("Skipping IfcCartesianPoint #{entityLabel}: it has {count} coordinates, expected 2 or 3",
                        cartesianPoint.EntityLabel, cartesianPoint.Coordinates.Count);
                    point = default;
                    is3D = false;
                    return false;
            }
        }

        private static XbimMatrix3D ToMatrix3D(IIfcCartesianTransformationOperator? transformationOperator) => transformationOperator switch
        {
            null => XbimMatrix3D.Identity,
            IIfcCartesianTransformationOperator2D operator2D => ToMatrix3D(operator2D),
            // The base-type extension dispatches to the uniform and non-uniform 3D conversions.
            _ => transformationOperator.ToMatrix3D(),
        };

        /// <summary>
        /// Converts a 2D transformation operator, used by 2D annotation symbols, which the shared
        /// <see cref="IIfcCartesianTransformExtensions"/> do not support.
        /// </summary>
        private static XbimMatrix3D ToMatrix3D(IIfcCartesianTransformationOperator2D operator2D)
        {
            var xAxis = operator2D.Axis1 != null
                ? new XbimVector3D(operator2D.Axis1.X, operator2D.Axis1.Y, 0).Normalized()
                : new XbimVector3D(1, 0, 0);
            var yAxis = operator2D.Axis2 != null
                ? new XbimVector3D(operator2D.Axis2.X, operator2D.Axis2.Y, 0).Normalized()
                : new XbimVector3D(-xAxis.Y, xAxis.X, 0);

            double scaleX = operator2D.Scl;
            double scaleY = operator2D is IIfcCartesianTransformationOperator2DnonUniform nonUniform ? nonUniform.Scl2 : scaleX;

            var origin = operator2D.LocalOrigin;
            return new XbimMatrix3D(
                xAxis.X * scaleX, xAxis.Y * scaleX, 0, 0,
                yAxis.X * scaleY, yAxis.Y * scaleY, 0, 0,
                0, 0, 1, 0,
                origin?.X ?? 0, origin?.Y ?? 0, 0, 1);
        }

        private readonly struct Target
        {
            public Target(int productLabel, int contextLabel, string representationIdentifier)
            {
                ProductLabel = productLabel;
                ContextLabel = contextLabel;
                RepresentationIdentifier = representationIdentifier;
            }

            public int ProductLabel { get; }
            public int ContextLabel { get; }
            public string RepresentationIdentifier { get; }
        }
    }
}
