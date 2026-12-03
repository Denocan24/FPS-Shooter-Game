using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace RickysSoftware
{
    public class OsmBuildingFootprint
    {
        public long Id;
        public string Type;
        public List<Vector3> Points = new List<Vector3>();
    }

    /// <summary>
    /// Structured OSM road way. NodeIds and Points are index-aligned.
    /// A NodeId of 0 marks a synthetic point (clipped boundary or
    /// interpolated subdivision point) that has no real OSM identity.
    /// Negative NodeIds are synthetic junction anchors created by the
    /// divided-highway corridor merge.
    /// </summary>
    public class OsmRoadData
    {
        public long WayId;
        public readonly List<long> NodeIds = new List<long>();
        public readonly List<Vector3> Points = new List<Vector3>();

        public string Highway;
        public string Name;
        public string Junction;

        public bool IsArea;
        public bool IsClosed;
        public bool IsOneWay;
        public bool IsBridge;
        public bool IsTunnel;

        public int Layer;
    }

    public class OsmImportStats
    {
        public int WaysParsed;
        public int RoadWaysAccepted;
        public int AreaWaysRejected;
        public int ClosedNonRoundaboutWaysRejected;
        public int RoundaboutWaysAccepted;
        public int PointsExtracted;
        public int PointsAfterSimplify;
        public int ProtectedNodesPreserved;
        public int GraphNodesReusedByOsmId;
        public int SyntheticPointsCreated;
        public int FallbackSnapsPerformed;
        public int FallbackSnapsRejected;
        public int ZeroLengthEdgesSkipped;
        public int DuplicateEdgesSkipped;
        public int MissingNodeReferences;
        public int CorridorsMerged;
        public int CorridorWaysConsumed;
        public int JunctionAnchorsCreated;

        public string BuildSummary()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("[OSM Import] ways parsed: ").Append(WaysParsed);
            sb.Append(", accepted: ").Append(RoadWaysAccepted);
            sb.Append(", area rejected: ").Append(AreaWaysRejected);
            sb.Append(", closed non-roundabout rejected: ").Append(ClosedNonRoundaboutWaysRejected);
            sb.Append(", roundabouts accepted: ").Append(RoundaboutWaysAccepted);
            sb.Append(" | points extracted: ").Append(PointsExtracted);
            sb.Append(", after simplify: ").Append(PointsAfterSimplify);
            sb.Append(", protected shared nodes: ").Append(ProtectedNodesPreserved);
            sb.Append(", synthetic points: ").Append(SyntheticPointsCreated);
            sb.Append(" | corridors merged: ").Append(CorridorsMerged);
            sb.Append(" (ways consumed: ").Append(CorridorWaysConsumed).Append(')');
            sb.Append(", junction anchors: ").Append(JunctionAnchorsCreated);
            sb.Append(" | graph nodes reused by OSM id: ").Append(GraphNodesReusedByOsmId);
            sb.Append(", fallback snaps: ").Append(FallbackSnapsPerformed);
            sb.Append(" (rejected: ").Append(FallbackSnapsRejected).Append(')');
            sb.Append(" | zero-length edges skipped: ").Append(ZeroLengthEdgesSkipped);
            sb.Append(", duplicate edges skipped: ").Append(DuplicateEdgesSkipped);
            sb.Append(", missing node refs: ").Append(MissingNodeReferences);
            return sb.ToString();
        }
    }


    public static class OsmRoadExtractor
    {
        private const double EarthRadiusMeters = 6378137.0;

        public static List<List<Vector3>> ExtractRoadsRelativeToCenter(
            TextAsset osmFile,
            Vector3 center,
            float unityUnitsPerMeter = 1f
        )
        {
            if (osmFile == null)
            {
                Debug.LogError("OSM file is null.");
                return new List<List<Vector3>>();
            }

            return ExtractRoadsRelativeToCenter(osmFile.text, center, unityUnitsPerMeter);
        }

        public static List<List<Vector3>> ExtractRoadsRelativeToCenter(
            string osmXml,
            Vector3 center,
            float unityUnitsPerMeter = 1f
        )
        {
            return ExtractRoadsRelativeToCenter(osmXml, center, unityUnitsPerMeter, true, true);
        }

        public static List<List<Vector3>> ExtractRoadsRelativeToCenter(
            string osmXml,
            Vector3 center,
            float unityUnitsPerMeter,
            bool includeServiceRoads,
            bool includeLinkRoads
        )
        {
            return ExtractRoadsRelativeToCenter(osmXml, center, unityUnitsPerMeter,
                includeServiceRoads, includeLinkRoads, true, true, true, true, false);
        }

        public static List<List<Vector3>> ExtractRoadsRelativeToCenter(
            string osmXml,
            Vector3 center,
            float unityUnitsPerMeter,
            bool includeServiceRoads,
            bool includeLinkRoads,
            bool includeArterialRoads,
            bool includeOneWayRoads,
            bool includeGradeSeparatedRoads,
            bool includeMotorways,
            bool clipToDeclaredBounds,
            List<bool> oneWayFlags = null
        )
        {
            List<OsmRoadData> roadData = ExtractRoadDataRelativeToCenter(
                osmXml, center, unityUnitsPerMeter,
                includeServiceRoads, includeLinkRoads, includeArterialRoads,
                includeOneWayRoads, includeGradeSeparatedRoads, includeMotorways,
                clipToDeclaredBounds, null);

            List<List<Vector3>> roads = new List<List<Vector3>>(roadData.Count);
            foreach (OsmRoadData road in roadData)
            {
                roads.Add(new List<Vector3>(road.Points));
                oneWayFlags?.Add(road.IsOneWay);
            }

            return roads;
        }

        /// <summary>
        /// Extracts road ways as structured data, preserving OSM node IDs and
        /// topology-relevant tags. NodeIds and Points are index-aligned; synthetic
        /// points (clipped boundaries) get NodeId 0.
        /// </summary>
        public static List<OsmRoadData> ExtractRoadDataRelativeToCenter(
            string osmXml,
            Vector3 center,
            float unityUnitsPerMeter,
            bool includeServiceRoads,
            bool includeLinkRoads,
            bool includeArterialRoads,
            bool includeOneWayRoads,
            bool includeGradeSeparatedRoads,
            bool includeMotorways,
            bool clipToDeclaredBounds,
            OsmImportStats stats = null
        )
        {
            Dictionary<long, OsmNode> nodes = new Dictionary<long, OsmNode>();
            List<OsmWay> ways = new List<OsmWay>();

            XmlDocument doc = new XmlDocument();
            doc.LoadXml(osmXml);

            XmlNode osmRoot = doc.SelectSingleNode("/osm");

            if (osmRoot == null)
            {
                Debug.LogError("Invalid OSM XML.");
                return new List<OsmRoadData>();
            }

            ParseOsm(osmRoot, nodes, ways);

            if (nodes.Count == 0)
            {
                Debug.LogError("No OSM nodes found.");
                return new List<OsmRoadData>();
            }

            bool hasDeclaredBounds = TryGetDeclaredBounds(osmRoot, out OsmGeoBounds declaredBounds);
            OsmGeoCenter geoCenter = hasDeclaredBounds ? declaredBounds.Center : CalculateGeoCenter(nodes);

            List<OsmRoadData> roads = new List<OsmRoadData>();

            foreach (OsmWay way in ways)
            {
                if (!way.Tags.ContainsKey("highway"))
                    continue;

                if (stats != null) stats.WaysParsed++;

                if (!IsRoad(way, includeServiceRoads, includeLinkRoads,
                    includeArterialRoads, includeOneWayRoads, includeGradeSeparatedRoads,
                    includeMotorways))
                    continue;

                if (!IsLinearRoadWay(way.Tags, way.NodeRefs, stats))
                    continue;

                if (stats != null) stats.RoadWaysAccepted++;

                OsmRoadData template = new OsmRoadData
                {
                    WayId = way.Id,
                    Highway = way.Tags.TryGetValue("highway", out string hw) ? hw : null,
                    Name = way.Tags.TryGetValue("name", out string nm) ? nm : null,
                    Junction = way.Tags.TryGetValue("junction", out string jn) ? jn : null,
                    IsArea = false,
                    IsClosed = way.NodeRefs.Count >= 3 && way.NodeRefs[0] == way.NodeRefs[way.NodeRefs.Count - 1],
                    IsOneWay = IsOneWay(way),
                    IsBridge = way.Tags.TryGetValue("bridge", out string br) &&
                        !string.Equals(br, "no", StringComparison.OrdinalIgnoreCase),
                    IsTunnel = way.Tags.TryGetValue("tunnel", out string tu) &&
                        !string.Equals(tu, "no", StringComparison.OrdinalIgnoreCase),
                    Layer = way.Tags.TryGetValue("layer", out string ly) && int.TryParse(ly, out int li) ? li : 0
                };

                OsmRoadData current = null;

                void Flush()
                {
                    if (current != null && current.Points.Count >= 2)
                    {
                        if (HasPlanarSpan(current.Points))
                        {
                            roads.Add(current);
                            if (stats != null) stats.PointsExtracted += current.Points.Count;
                        }
                    }
                    current = null;
                }

                for (int i = 1; i < way.NodeRefs.Count; i++)
                {
                    long idA = way.NodeRefs[i - 1];
                    long idB = way.NodeRefs[i];

                    if (!nodes.TryGetValue(idA, out OsmNode first) ||
                        !nodes.TryGetValue(idB, out OsmNode second))
                    {
                        if (stats != null) stats.MissingNodeReferences++;
                        Flush();
                        continue;
                    }

                    double latA = first.Latitude;
                    double lonA = first.Longitude;
                    double latB = second.Latitude;
                    double lonB = second.Longitude;

                    bool movedA = false;
                    bool movedB = false;

                    if (clipToDeclaredBounds && hasDeclaredBounds)
                    {
                        double origLatA = latA, origLonA = lonA, origLatB = latB, origLonB = lonB;
                        if (!TryClipSegmentToBounds(declaredBounds,
                            ref latA, ref lonA, ref latB, ref lonB))
                        {
                            Flush();
                            continue;
                        }
                        movedA = latA != origLatA || lonA != origLonA;
                        movedB = latB != origLatB || lonB != origLonB;
                    }

                    // Clipped boundary points are synthetic: they must not receive
                    // the real OSM node ID, because they are not the same location.
                    long effectiveIdA = movedA ? 0 : idA;
                    long effectiveIdB = movedB ? 0 : idB;

                    Vector3 pointA = LatLonToUnityRelativeToCenter(latA, lonA,
                        geoCenter.Latitude, geoCenter.Longitude, center, unityUnitsPerMeter);
                    Vector3 pointB = LatLonToUnityRelativeToCenter(latB, lonB,
                        geoCenter.Latitude, geoCenter.Longitude, center, unityUnitsPerMeter);

                    if (current != null && current.Points.Count > 0 &&
                        Vector3.SqrMagnitude(current.Points[current.Points.Count - 1] - pointA) > 0.0001f)
                    {
                        Flush();
                    }

                    if (current == null)
                    {
                        current = new OsmRoadData
                        {
                            WayId = template.WayId,
                            Highway = template.Highway,
                            Name = template.Name,
                            Junction = template.Junction,
                            IsArea = template.IsArea,
                            IsClosed = template.IsClosed,
                            IsOneWay = template.IsOneWay,
                            IsBridge = template.IsBridge,
                            IsTunnel = template.IsTunnel,
                            Layer = template.Layer
                        };
                        current.Points.Add(pointA);
                        current.NodeIds.Add(effectiveIdA);
                    }

                    if (Vector3.SqrMagnitude(current.Points[current.Points.Count - 1] - pointB) > 0.0001f)
                    {
                        current.Points.Add(pointB);
                        current.NodeIds.Add(effectiveIdB);
                    }
                }

                Flush();
            }

            return roads;
        }

        private static bool HasPlanarSpan(List<Vector3> points)
        {
            if (points == null || points.Count < 2)
                return false;

            Vector3 first = points[0];
            for (int i = 1; i < points.Count; i++)
            {
                float dx = points[i].x - first.x;
                float dz = points[i].z - first.z;
                if (dx * dx + dz * dz > 0.0001f)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// A way is not a linear road when it represents an area (area=yes,
        /// pedestrian plazas, parking surfaces) or a closed polygon that is not
        /// an explicitly tagged circular road (junction=roundabout/circular).
        /// </summary>
        private static bool IsLinearRoadWay(
            Dictionary<string, string> tags,
            List<long> nodeRefs,
            OsmImportStats stats)
        {
            if (tags == null || !tags.ContainsKey("highway"))
                return false;

            bool isArea =
                tags.TryGetValue("area", out string areaValue) &&
                string.Equals(areaValue, "yes", StringComparison.OrdinalIgnoreCase);

            if (isArea)
            {
                if (stats != null) stats.AreaWaysRejected++;
                return false;
            }

            bool isClosed =
                nodeRefs != null &&
                nodeRefs.Count >= 3 &&
                nodeRefs[0] == nodeRefs[nodeRefs.Count - 1];

            if (isClosed)
            {
                bool isCircularRoad =
                    tags.TryGetValue("junction", out string junction) &&
                    (string.Equals(junction, "roundabout", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(junction, "circular", StringComparison.OrdinalIgnoreCase));

                if (!isCircularRoad)
                {
                    if (stats != null) stats.ClosedNonRoundaboutWaysRejected++;
                    return false;
                }

                if (stats != null) stats.RoundaboutWaysAccepted++;
            }

            return true;
        }


        public static List<Vector3> ExtractFlattenedRoadsRelativeToCenter(
            TextAsset osmFile,
            Vector3 center,
            float unityUnitsPerMeter = 1f
        )
        {
            List<List<Vector3>> roads = ExtractRoadsRelativeToCenter(
                osmFile,
                center,
                unityUnitsPerMeter
            );

            return FlattenRoads(roads);
        }

        public static List<Vector3> ExtractFlattenedRoadsRelativeToCenter(
            string osmXml,
            Vector3 center,
            float unityUnitsPerMeter = 1f
        )
        {
            List<List<Vector3>> roads = ExtractRoadsRelativeToCenter(
                osmXml,
                center,
                unityUnitsPerMeter
            );

            return FlattenRoads(roads);
        }

        public static List<Vector3> FlattenRoads(List<List<Vector3>> roads)
        {
            List<Vector3> result = new List<Vector3>();

            if (roads == null)
                return result;

            foreach (List<Vector3> road in roads)
            {
                if (road == null)
                    continue;

                result.AddRange(road);
            }

            return result;
        }

        public static List<OsmBuildingFootprint> ExtractBuildingFootprintsRelativeToCenter(
            string osmXml, Vector3 center, float unityUnitsPerMeter = 1f,
            bool clipToDeclaredBounds = false)
        {
            Dictionary<long, OsmNode> nodes = new Dictionary<long, OsmNode>();
            List<OsmWay> ways = new List<OsmWay>();
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(osmXml);
            XmlNode osmRoot = doc.SelectSingleNode("/osm");
            if (osmRoot == null)
                return new List<OsmBuildingFootprint>();

            ParseOsm(osmRoot, nodes, ways);
            if (nodes.Count == 0)
                return new List<OsmBuildingFootprint>();

            bool hasDeclaredBounds = TryGetDeclaredBounds(osmRoot, out OsmGeoBounds declaredBounds);
            OsmGeoCenter geoCenter = hasDeclaredBounds ? declaredBounds.Center : CalculateGeoCenter(nodes);
            List<OsmBuildingFootprint> footprints = new List<OsmBuildingFootprint>();
            foreach (OsmWay way in ways)
            {
                if (!way.Tags.TryGetValue("building", out string buildingType) ||
                    string.Equals(buildingType, "no", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (clipToDeclaredBounds && hasDeclaredBounds)
                {
                    bool allInside = true;
                    foreach (long nodeRef in way.NodeRefs)
                    {
                        if (!nodes.TryGetValue(nodeRef, out OsmNode node))
                            continue;
                        if (!declaredBounds.Contains(node.Latitude, node.Longitude))
                        {
                            allInside = false;
                            break;
                        }
                    }
                    if (!allInside)
                        continue;
                }

                OsmBuildingFootprint footprint = new OsmBuildingFootprint
                {
                    Id = way.Id,
                    Type = buildingType
                };
                bool missingNode = false;
                foreach (long nodeRef in way.NodeRefs)
                {
                    if (!nodes.TryGetValue(nodeRef, out OsmNode node))
                    {
                        missingNode = true;
                        break;
                    }
                    footprint.Points.Add(LatLonToUnityRelativeToCenter(
                        node.Latitude, node.Longitude, geoCenter.Latitude, geoCenter.Longitude,
                        center, unityUnitsPerMeter));
                }

                if (missingNode)
                    continue;

                if (footprint.Points.Count > 1 &&
                    Vector3.SqrMagnitude(footprint.Points[0] - footprint.Points[^1]) < 0.0001f)
                    footprint.Points.RemoveAt(footprint.Points.Count - 1);
                if (footprint.Points.Count >= 3)
                    footprints.Add(footprint);
            }
            return footprints;
        }

        private static void ParseOsm(
            XmlNode osmRoot,
            Dictionary<long, OsmNode> nodes,
            List<OsmWay> ways
        )
        {
            foreach (XmlNode child in osmRoot.ChildNodes)
            {
                if (child.Name == "node")
                {
                    long id = ParseLong(child.Attributes?["id"]?.Value);
                    double lat = ParseDouble(child.Attributes?["lat"]?.Value);
                    double lon = ParseDouble(child.Attributes?["lon"]?.Value);

                    nodes[id] = new OsmNode
                    {
                        Id = id,
                        Latitude = lat,
                        Longitude = lon
                    };
                }
                else if (child.Name == "way")
                {
                    OsmWay way = new OsmWay
                    {
                        Id = ParseLong(child.Attributes?["id"]?.Value)
                    };

                    foreach (XmlNode wayChild in child.ChildNodes)
                    {
                        if (wayChild.Name == "nd")
                        {
                            long refId = ParseLong(wayChild.Attributes?["ref"]?.Value);
                            way.NodeRefs.Add(refId);
                        }
                        else if (wayChild.Name == "tag")
                        {
                            string key = wayChild.Attributes?["k"]?.Value;
                            string value = wayChild.Attributes?["v"]?.Value;

                            if (!string.IsNullOrEmpty(key))
                            {
                                way.Tags[key] = value;
                            }
                        }
                    }

                    ways.Add(way);
                }
            }
        }

        private static OsmGeoCenter CalculateGeoCenter(Dictionary<long, OsmNode> nodes)
        {
            double minLat = double.MaxValue;
            double maxLat = double.MinValue;
            double minLon = double.MaxValue;
            double maxLon = double.MinValue;

            foreach (OsmNode node in nodes.Values)
            {
                if (node.Latitude < minLat)
                    minLat = node.Latitude;

                if (node.Latitude > maxLat)
                    maxLat = node.Latitude;

                if (node.Longitude < minLon)
                    minLon = node.Longitude;

                if (node.Longitude > maxLon)
                    maxLon = node.Longitude;
            }

            return new OsmGeoCenter
            {
                Latitude = (minLat + maxLat) * 0.5,
                Longitude = (minLon + maxLon) * 0.5
            };
        }

        private static bool TryGetDeclaredBounds(XmlNode osmRoot, out OsmGeoBounds bounds)
        {
            bounds = default;
            XmlNode boundsNode = osmRoot?.SelectSingleNode("bounds");
            if (boundsNode?.Attributes == null)
                return false;

            string minLat = boundsNode.Attributes["minlat"]?.Value;
            string minLon = boundsNode.Attributes["minlon"]?.Value;
            string maxLat = boundsNode.Attributes["maxlat"]?.Value;
            string maxLon = boundsNode.Attributes["maxlon"]?.Value;
            if (string.IsNullOrWhiteSpace(minLat) || string.IsNullOrWhiteSpace(minLon) ||
                string.IsNullOrWhiteSpace(maxLat) || string.IsNullOrWhiteSpace(maxLon))
                return false;

            bounds = new OsmGeoBounds
            {
                MinLatitude = ParseDouble(minLat),
                MinLongitude = ParseDouble(minLon),
                MaxLatitude = ParseDouble(maxLat),
                MaxLongitude = ParseDouble(maxLon)
            };
            return bounds.MaxLatitude > bounds.MinLatitude && bounds.MaxLongitude > bounds.MinLongitude;
        }

        private static bool TryClipSegmentToBounds(OsmGeoBounds bounds,
            ref double latitudeA, ref double longitudeA, ref double latitudeB, ref double longitudeB)
        {
            double deltaLongitude = longitudeB - longitudeA;
            double deltaLatitude = latitudeB - latitudeA;
            double t0 = 0.0;
            double t1 = 1.0;

            bool Clip(double p, double q)
            {
                if (Math.Abs(p) < 1e-12)
                    return q >= 0.0;
                double ratio = q / p;
                if (p < 0.0)
                {
                    if (ratio > t1) return false;
                    if (ratio > t0) t0 = ratio;
                }
                else
                {
                    if (ratio < t0) return false;
                    if (ratio < t1) t1 = ratio;
                }
                return true;
            }

            if (!Clip(-deltaLongitude, longitudeA - bounds.MinLongitude) ||
                !Clip(deltaLongitude, bounds.MaxLongitude - longitudeA) ||
                !Clip(-deltaLatitude, latitudeA - bounds.MinLatitude) ||
                !Clip(deltaLatitude, bounds.MaxLatitude - latitudeA))
                return false;

            double originalLatitude = latitudeA;
            double originalLongitude = longitudeA;
            latitudeA = originalLatitude + t0 * deltaLatitude;
            longitudeA = originalLongitude + t0 * deltaLongitude;
            latitudeB = originalLatitude + t1 * deltaLatitude;
            longitudeB = originalLongitude + t1 * deltaLongitude;
            return true;
        }

        private static Vector3 LatLonToUnityRelativeToCenter(
            double latitude,
            double longitude,
            double centerLatitude,
            double centerLongitude,
            Vector3 unityCenter,
            float unityUnitsPerMeter
        )
        {
            double latRad = latitude * Mathf.Deg2Rad;
            double lonRad = longitude * Mathf.Deg2Rad;
            double centerLatRad = centerLatitude * Mathf.Deg2Rad;
            double centerLonRad = centerLongitude * Mathf.Deg2Rad;

            double xMeters = EarthRadiusMeters * (lonRad - centerLonRad) * Math.Cos(centerLatRad);
            double zMeters = EarthRadiusMeters * (latRad - centerLatRad);

            float x = (float)(xMeters * unityUnitsPerMeter);
            float z = (float)(zMeters * unityUnitsPerMeter);

            return unityCenter + new Vector3(x, 0f, z);
        }

        private static bool IsRoad(OsmWay way, bool includeServiceRoads, bool includeLinkRoads,
            bool includeArterialRoads, bool includeOneWayRoads, bool includeGradeSeparatedRoads,
            bool includeMotorways)
        {
            if (!way.Tags.TryGetValue("highway", out string highwayType))
                return false;

            if (!includeOneWayRoads && way.Tags.TryGetValue("oneway", out string oneWay) &&
                !string.Equals(oneWay, "no", StringComparison.OrdinalIgnoreCase) && oneWay != "0")
                return false;
            if (!includeGradeSeparatedRoads)
            {
                if (way.Tags.TryGetValue("bridge", out string bridge) &&
                    !string.Equals(bridge, "no", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (way.Tags.TryGetValue("tunnel", out string tunnel) &&
                    !string.Equals(tunnel, "no", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (way.Tags.TryGetValue("layer", out string layer) && layer != "0")
                    return false;
            }

            switch (highwayType)
            {
                case "motorway":
                case "trunk":
                    return includeMotorways;

                case "primary":
                case "secondary":
                    return includeArterialRoads;

                case "tertiary":
                case "unclassified":
                case "residential":
                case "living_street":
                case "road":
                    return true;

                case "service":
                    return includeServiceRoads;

                case "motorway_link":
                case "trunk_link":
                case "primary_link":
                case "secondary_link":
                case "tertiary_link":
                    return includeLinkRoads;

                default:
                    return false;
            }
        }

        private static double ParseDouble(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0.0;

            return double.Parse(value, CultureInfo.InvariantCulture);
        }

        private static long ParseLong(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0;

            return long.Parse(value, CultureInfo.InvariantCulture);
        }

        private class OsmNode
        {
            public long Id;
            public double Latitude;
            public double Longitude;
        }

        private class OsmWay
        {
            public long Id;
            public List<long> NodeRefs = new List<long>();
            public Dictionary<string, string> Tags = new Dictionary<string, string>();
        }

        private struct OsmGeoCenter
        {
            public double Latitude;
            public double Longitude;
        }

        private struct OsmGeoBounds
        {
            public double MinLatitude;
            public double MinLongitude;
            public double MaxLatitude;
            public double MaxLongitude;

            public OsmGeoCenter Center => new OsmGeoCenter
            {
                Latitude = (MinLatitude + MaxLatitude) * 0.5,
                Longitude = (MinLongitude + MaxLongitude) * 0.5
            };

            public bool Contains(double latitude, double longitude)
            {
                return latitude >= MinLatitude && latitude <= MaxLatitude &&
                    longitude >= MinLongitude && longitude <= MaxLongitude;
            }
        }

        private static bool IsOneWay(OsmWay way)
        {
            return way.Tags.TryGetValue("oneway", out string oneWay) &&
                !string.Equals(oneWay, "no", StringComparison.OrdinalIgnoreCase) && oneWay != "0";
        }
    }
}
