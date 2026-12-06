import { useMemo } from 'react';
import ReactFlow, { Background, Controls, MarkerType, Handle, Position, type Node, type Edge, type NodeProps } from 'reactflow';
import 'reactflow/dist/style.css';
import dagre from 'dagre';
import type { StructuredLearningDocumentEntity, StructuredLearningConnection } from '../lib/api/structuredLearningApi';
import { getNodeKind, NODE_KIND_STYLES, isSecondaryEdge } from './KnowledgeGraphSection';

const NODE_WIDTH = 240;
const NODE_WIDTH_LARGE = 300;
const NODE_HEIGHT = 84;
const NODE_HEIGHT_LARGE = 104;
const TITLE_ID = '__engram-title__';

/** Custom node renderer reusing the same color-coded "kind" look as the old
 * TreeNode boxes, but as a real React Flow node with top/bottom connection
 * handles so dagre-computed edges draw as actual lines into/out of it. */
function EntityNode({ data }: NodeProps<{ label: string; subtitle: string; ontologicalClass?: string | null; kind: ReturnType<typeof getNodeKind> | 'Title'; large: boolean }>) {
  if (data.kind === 'Title') {
    return (
      <div className={`rounded-xl border-2 border-amber-400/60 bg-amber-500/15 text-center font-bold text-amber-200 shadow-md ${data.large ? 'px-8 py-4 text-xl' : 'px-5 py-3 text-base'}`}>
        {data.label}
        <Handle type="source" position={Position.Bottom} className="!bg-amber-400" />
      </div>
    );
  }
  const style = NODE_KIND_STYLES[data.kind];
  return (
    <div className={`flex flex-col items-center justify-center gap-1 rounded-lg border text-center shadow-sm ${style} ${data.large ? 'min-h-[88px] min-w-[260px] px-6 py-4 text-base' : 'min-h-[70px] min-w-[200px] px-4 py-3 text-sm'}`}>
      <Handle type="target" position={Position.Top} className="!bg-slate-500" />
      <div className="font-medium leading-snug">{data.label}</div>
      <div className={`opacity-70 ${data.large ? 'text-xs' : 'text-[11px]'}`}>{data.subtitle}</div>
      {data.ontologicalClass && <div className={`italic opacity-60 ${data.large ? 'text-[12px]' : 'text-[10px]'}`}>Class: {data.ontologicalClass}</div>}
      <Handle type="source" position={Position.Bottom} className="!bg-slate-500" />
    </div>
  );
}

const nodeTypes = { entity: EntityNode };

/** Lays out one Engram's entities/connections as a real node-and-edge graph
 * (React Flow + dagre top-down tree layout) instead of hand-built flex/div
 * boxes — every parent→child relationship is an actual line with an
 * arrowhead and its relationship label sitting on the line itself (2026-11-28
 * UX request: "no veo Red neuronal como padre y sus hijos ni sus relaciones
 * en los vértices"). Unlike the old tree builder, EVERY entity becomes a
 * visible node (no hidden "orphans" chip list) since dagre places
 * disconnected nodes safely without overlapping the main tree. */
export default function KnowledgeGraphFlow({
  title,
  entities,
  connections,
  rootEntityName,
  showSecondary,
  large = false,
  height = 480,
}: {
  title: string;
  entities: StructuredLearningDocumentEntity[];
  connections: StructuredLearningConnection[];
  rootEntityName: string | null | undefined;
  showSecondary: boolean;
  large?: boolean;
  height?: number | string;
}) {
  const { nodes, edges } = useMemo(() => {
    const visibleConnections = showSecondary ? connections : connections.filter((c) => !isSecondaryEdge(c.EpistemicStatus));
    const targetIds = new Set(visibleConnections.map((c) => c.TargetEntityId));
    const modelRoot = rootEntityName ? entities.find((e) => e.CanonicalName.toLowerCase() === rootEntityName.toLowerCase()) : undefined;
    const rootIds = new Set<string>(entities.filter((e) => !targetIds.has(e.EntityId)).map((e) => e.EntityId));
    if (modelRoot) rootIds.add(modelRoot.EntityId);

    const nodeWidth = large ? NODE_WIDTH_LARGE : NODE_WIDTH;
    const nodeHeight = large ? NODE_HEIGHT_LARGE : NODE_HEIGHT;

    const graph = new dagre.graphlib.Graph();
    graph.setDefaultEdgeLabel(() => ({}));
    graph.setGraph({ rankdir: 'TB', nodesep: large ? 70 : 56, ranksep: large ? 130 : 110 });

    graph.setNode(TITLE_ID, { width: nodeWidth, height: nodeHeight });
    entities.forEach((entity) => graph.setNode(entity.EntityId, { width: nodeWidth, height: nodeHeight }));

    const rfEdges: Edge[] = [];
    rootIds.forEach((rootId) => {
      graph.setEdge(TITLE_ID, rootId);
      rfEdges.push({
        id: `title-${rootId}`,
        source: TITLE_ID,
        target: rootId,
        type: 'smoothstep',
        markerEnd: { type: MarkerType.ArrowClosed, color: '#fbbf24' },
        style: { stroke: '#fbbf24', strokeWidth: 2 },
      });
    });
    visibleConnections.forEach((connection) => {
      const labelWidth = Math.min(260, connection.RelationshipLabel.length * (large ? 7.5 : 6.5) + 24);
      graph.setEdge(connection.SourceEntityId, connection.TargetEntityId, { width: labelWidth, height: large ? 26 : 20, labelpos: 'c' });
      const secondary = isSecondaryEdge(connection.EpistemicStatus);
      rfEdges.push({
        id: connection.ConnectionId,
        source: connection.SourceEntityId,
        target: connection.TargetEntityId,
        type: 'smoothstep',
        label: connection.RelationshipLabel,
        labelStyle: { fill: secondary ? '#64748b' : '#fbbf24', fontStyle: secondary ? 'italic' : 'normal', fontSize: large ? 13 : 11 },
        labelBgStyle: { fill: '#0f172a', fillOpacity: 0.9 },
        labelBgPadding: [6, 3],
        labelBgBorderRadius: 4,
        markerEnd: { type: MarkerType.ArrowClosed, color: secondary ? '#475569' : '#64748b' },
        style: { stroke: secondary ? '#475569' : '#64748b', strokeWidth: secondary ? 1.5 : 2, strokeDasharray: secondary ? '4 3' : undefined },
      });
    });

    dagre.layout(graph);

    const rfNodes: Node[] = [
      {
        id: TITLE_ID,
        type: 'entity',
        data: { label: title, subtitle: '', kind: 'Title', large },
        position: { x: graph.node(TITLE_ID).x - nodeWidth / 2, y: graph.node(TITLE_ID).y - nodeHeight / 2 },
        draggable: false,
      },
      ...entities.map((entity): Node => {
        const pos = graph.node(entity.EntityId);
        return {
          id: entity.EntityId,
          type: 'entity',
          data: { label: entity.CanonicalName, subtitle: entity.EntityType, ontologicalClass: entity.OntologicalClass, kind: getNodeKind(entity.EntityType), large },
          position: { x: pos.x - nodeWidth / 2, y: pos.y - nodeHeight / 2 },
          draggable: false,
        };
      }),
    ];

    return { nodes: rfNodes, edges: rfEdges };
  }, [title, entities, connections, rootEntityName, showSecondary, large]);

  return (
    <div style={{ height }} className="w-full overflow-hidden rounded-lg border border-white/10 bg-slate-950/40">
      <ReactFlow nodes={nodes} edges={edges} nodeTypes={nodeTypes} fitView fitViewOptions={{ padding: 0.2 }} minZoom={0.05} maxZoom={2} proOptions={{ hideAttribution: true }} nodesConnectable={false} edgesFocusable={false} elementsSelectable={false}>
        <Background color="#334155" gap={24} />
        <Controls showInteractive={false} />
      </ReactFlow>
    </div>
  );
}
