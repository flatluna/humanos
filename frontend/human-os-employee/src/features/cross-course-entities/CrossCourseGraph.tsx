import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import ForceGraph2D, { type ForceGraphMethods } from 'react-force-graph-2d';
import type { CrossCourseEntitiesResponse } from './api/crossCourseEntitiesApi';

export interface CrossCourseGraphProps {
  data: CrossCourseEntitiesResponse;
  /** Only entities present in >= this many of the crossed courses are
   * rendered — with hundreds of single-course entities the force graph
   * would otherwise be an unreadable hairball. Defaults to 2 (the
   * cross-course signal the page exists to surface). */
  minCoursesCount?: number;
  selectedEntityId: string | null;
  onSelectEntity: (entityId: string) => void;
  isEn: boolean;
  /** When true, the canvas fills most of the viewport instead of the
   * compact default height — toggled by the caller's expand/collapse
   * button so the graph can be inspected up close. */
  fullscreen?: boolean;
}

type GraphNodeKind = 'course' | 'entity';

interface GraphNode {
  id: string;
  kind: GraphNodeKind;
  label: string;
  radius: number;
  color: string;
  entityId?: string;
  x?: number;
  y?: number;
  fx?: number;
  fy?: number;
}

interface GraphLink {
  source: string;
  target: string;
  occurrences: number;
}

const COURSE_COLOR = '#f59e0b'; // Amber — anchors
const ENTITY_COLORS: Record<string, string> = {
  GeneralConcept: '#60a5fa',
  Technology: '#818cf8',
  PersonRole: '#c084fc',
  FinancialConcept: '#34d399',
  FinancialStructure: '#10b981',
  Procedure: '#06b6d4',
  Article: '#f59e0b',
  LegalArticle: '#f59e0b',
  LawArticle: '#f59e0b',
  LegalProvision: '#f59e0b',
  Clause: '#fbbf24',
  LegalReference: '#fbbf24',
  LegalDocument: '#38bdf8',
  LegalRule: '#818cf8',
  SocialGroup: '#a78bfa',
  Crime: '#f43f5e',
  CriminalOrganization: '#e11d48',
  AdministrativeMeasure: '#a855f7',
  AuthorityRole: '#6366f1',
};
// Deterministic fallback palette for entity types not in ENTITY_COLORS above
// — keeps legend colors stable across re-renders instead of a single flat
// "everything unlisted is the same blue" bucket.
const FALLBACK_PALETTE = [
  '#38bdf8',
  '#f472b6',
  '#fb923c',
  '#a3e635',
  '#2dd4bf',
  '#e879f9',
  '#facc15',
  '#4ade80',
];

function colorForEntityType(entityType: string): string {
  if (ENTITY_COLORS[entityType]) return ENTITY_COLORS[entityType];
  let hash = 0;
  for (let i = 0; i < entityType.length; i++) {
    hash = (hash * 31 + entityType.charCodeAt(i)) >>> 0;
  }
  return FALLBACK_PALETTE[hash % FALLBACK_PALETTE.length];
}

/** "Course ⇄ shared entity" bipartite graph for the cross-course-entities
 * page. Course nodes are fixed in a ring so the layout stays legible; entity
 * nodes (sized by total citations) are pulled toward every course they
 * appear in, visually clustering the concepts each pair/trio of courses
 * actually shares. Complements (doesn't replace) the searchable list view. */
export function CrossCourseGraph({
  data,
  minCoursesCount = 2,
  selectedEntityId,
  onSelectEntity,
  isEn,
  fullscreen = false,
}: CrossCourseGraphProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const fgRef = useRef<ForceGraphMethods<GraphNode, GraphLink> | undefined>(undefined);
  const [size, setSize] = useState({ width: 800, height: 560 });

  useEffect(() => {
    const el = containerRef.current;
    if (!el) return;
    const observer = new ResizeObserver((entries) => {
      const entry = entries[0];
      if (!entry) return;
      setSize({ width: entry.contentRect.width, height: entry.contentRect.height });
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, []);

  // Re-fit the view whenever the container is resized (e.g. the caller
  // toggles fullscreen) so the graph doesn't stay zoomed/offset for the
  // old, smaller canvas size.
  useEffect(() => {
    const id = window.setTimeout(() => fgRef.current?.zoomToFit(400, 60), 50);
    return () => window.clearTimeout(id);
  }, [size.width, size.height]);

  const graphEntities = useMemo(
    () => data.entities.filter((e) => e.distinctCoursesCount >= minCoursesCount),
    [data.entities, minCoursesCount],
  );

  // Legend: one entry per distinct entity type actually present in the
  // filtered set, with its color and how many entities share it — lets the
  // user map node color back to a concrete concept category.
  const legend = useMemo(() => {
    const counts = new Map<string, number>();
    for (const entity of graphEntities) {
      const type = entity.entityType || 'Concept';
      counts.set(type, (counts.get(type) ?? 0) + 1);
    }
    return Array.from(counts.entries())
      .map(([type, count]) => ({ type, count, color: colorForEntityType(type) }))
      .sort((a, b) => b.count - a.count);
  }, [graphEntities]);

  const graphData = useMemo(() => {
    const nodes: GraphNode[] = [];
    const links: GraphLink[] = [];

    // Fix course nodes on a ring so entities orbit a stable, readable
    // backbone instead of the whole graph drifting as forces settle.
    const courseCount = data.courses.length;
    const ringRadius = Math.max(120, courseCount * 70);
    data.courses.forEach((course, i) => {
      const angle = (2 * Math.PI * i) / Math.max(courseCount, 1);
      nodes.push({
        id: `course:${course.courseId}`,
        kind: 'course',
        label: course.courseName,
        radius: 16,
        color: COURSE_COLOR,
        fx: ringRadius * Math.cos(angle),
        fy: ringRadius * Math.sin(angle),
      });
    });

    for (const entity of graphEntities) {
      const nodeId = `entity:${entity.entityId}`;
      nodes.push({
        id: nodeId,
        kind: 'entity',
        label: entity.canonicalName,
        entityId: entity.entityId,
        radius: Math.min(4 + entity.totalOccurrences * 0.6, 14),
        color: colorForEntityType(entity.entityType || 'Concept'),
      });

      const citationsByCourse = new Map<string, number>();
      for (const occ of entity.occurrences) {
        citationsByCourse.set(occ.courseId, (citationsByCourse.get(occ.courseId) ?? 0) + 1);
      }
      for (const [courseId, occurrences] of citationsByCourse) {
        links.push({ source: nodeId, target: `course:${courseId}`, occurrences });
      }
    }

    return { nodes, links };
  }, [data.courses, graphEntities]);

  const handleNodeClick = useCallback(
    (node: GraphNode) => {
      if (node.kind === 'entity' && node.entityId) {
        onSelectEntity(node.entityId);
      }
    },
    [onSelectEntity],
  );

  return (
    <div
      ref={containerRef}
      className={`relative w-full overflow-hidden rounded-2xl border border-slate-200 bg-slate-950 dark:border-white/10 ${
        fullscreen ? 'h-full min-h-[480px]' : 'h-[calc(100vh-420px)] min-h-[480px]'
      }`}
    >
      {legend.length > 0 && (
        <div className="absolute left-3 top-3 z-10 max-w-[220px] space-y-1 rounded-xl border border-white/10 bg-slate-900/85 p-2.5 text-[11px] text-slate-200 backdrop-blur">
          <div className="flex items-center gap-1.5 pb-0.5 font-semibold text-slate-400">
            <span className="inline-block h-2.5 w-2.5 rounded-full" style={{ backgroundColor: COURSE_COLOR }} />
            {isEn ? 'Course' : 'Curso'}
          </div>
          {legend.map(({ type, count, color }) => (
            <div key={type} className="flex items-center gap-1.5">
              <span className="inline-block h-2.5 w-2.5 shrink-0 rounded-full" style={{ backgroundColor: color }} />
              <span className="truncate">{type}</span>
              <span className="ml-auto shrink-0 text-slate-400">{count}</span>
            </div>
          ))}
        </div>
      )}
      {graphEntities.length === 0 ? (
        <div className="flex h-full items-center justify-center p-8 text-center text-sm text-slate-400">
          {isEn
            ? `No entities repeat in ${minCoursesCount}+ courses. Try lowering the minimum.`
            : `Ninguna entidad se repite en ${minCoursesCount}+ cursos. Intenta bajar el mínimo.`}
        </div>
      ) : (
        <ForceGraph2D<GraphNode, GraphLink>
          ref={fgRef as React.MutableRefObject<ForceGraphMethods<GraphNode, GraphLink> | undefined>}
          width={size.width}
          height={size.height}
          graphData={graphData}
          backgroundColor="transparent"
          nodeId="id"
          nodeVal={(n) => n.radius}
          linkWidth={(l) => Math.min(0.5 + (l as GraphLink).occurrences * 0.3, 5)}
          linkColor={() => 'rgba(148, 163, 184, 0.35)'}
          nodeLabel={(n) =>
            n.kind === 'course'
              ? n.label
              : `${n.label} (${isEn ? 'click to inspect' : 'clic para ver detalle'})`
          }
          onNodeClick={handleNodeClick as any}
          nodeCanvasObject={(node, ctx, globalScale) => {
            const n = node as GraphNode;
            if (n.x === undefined || n.y === undefined) return;
            const isSelected = n.entityId && n.entityId === selectedEntityId;
            const isCourse = n.kind === 'course';

            ctx.save();
            ctx.beginPath();
            ctx.arc(n.x, n.y, n.radius, 0, 2 * Math.PI);
            ctx.fillStyle = n.color;
            ctx.fill();
            ctx.lineWidth = isSelected ? 3 : isCourse ? 2 : 1;
            ctx.strokeStyle = isSelected ? '#ffffff' : 'rgba(255, 255, 255, 0.55)';
            ctx.stroke();
            ctx.restore();

            if (isCourse || globalScale > 1.4 || isSelected) {
              ctx.save();
              const fontSize = isCourse ? Math.max(11 / globalScale, 4) : Math.max(8.5 / globalScale, 3.2);
              ctx.font = `${isCourse ? 'bold' : '600'} ${fontSize}px sans-serif`;
              ctx.textAlign = 'center';
              ctx.textBaseline = 'top';
              ctx.lineWidth = 3;
              ctx.strokeStyle = 'rgba(2, 6, 23, 0.9)';
              ctx.strokeText(n.label, n.x, n.y + n.radius + 2);
              ctx.fillStyle = isCourse ? '#fde68a' : '#e2e8f0';
              ctx.fillText(n.label, n.x, n.y + n.radius + 2);
              ctx.restore();
            }
          }}
          nodePointerAreaPaint={(node, color, ctx) => {
            const n = node as GraphNode;
            if (n.x === undefined || n.y === undefined) return;
            ctx.fillStyle = color;
            ctx.beginPath();
            ctx.arc(n.x, n.y, n.radius + 4, 0, 2 * Math.PI);
            ctx.fill();
          }}
          enableNodeDrag
          minZoom={0.2}
          maxZoom={5}
          onEngineStop={() => fgRef.current?.zoomToFit(400, 60)}
        />
      )}
    </div>
  );
}
