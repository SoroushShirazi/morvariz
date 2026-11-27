// Lazy manufacturing preview: authorized case asset -> in-browser geometry.
// Reuses ModelViewport (single renderer lifecycle) and the shared loader path.
// The component owns the parsed BufferGeometry and disposes it on unmount.

import { useEffect, useMemo, useRef, useState } from 'react';
import type { BufferGeometry } from 'three';
import { apiDownload } from '../api/client';
import { useLang } from '../i18n/lang';
import { Skeleton } from '../components/ui';
import { ModelViewport, webglAvailable } from './ModelViewport';
import type { ViewportHandle } from './ModelViewport';
import { isParsableModel } from './formats';
import { parseModelBuffer } from './parseModelBuffer';
import { RotateCw, TriangleExclamationPoint } from 'lucide-react';
import {
  VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerFrame, ViewerReadout, ViewerTool, ViewerToolGroup, ViewerToolbar,
} from './ViewerChrome';

export function CadCamPreview({ assetId, fileName, contentPath }: {
  assetId: string;
  fileName: string;
  contentPath?: string;
}) {
  const { t } = useLang();
  const [geometry, setGeometry] = useState<BufferGeometry | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [wireframe, setWireframe] = useState(false);
  const [box, setBox] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const [stats, setStats] = useState<{ triangles: number; vertices: number; box: number[] | null } | null>(null);
  const handle = useRef<ViewportHandle | null>(null);
  const supported = isParsableModel(fileName);
  const webgl = useMemo(() => webglAvailable(), []);

  useEffect(() => {
    let cancelled = false;
    let owned: BufferGeometry | null = null;
    setGeometry(null);
    setError(null);
    setStats(null);
    setLoading(true);
    if (!supported || !webgl) {
      setLoading(false);
      if (!supported) setError(t.pvPreviewUnsupported);
      return () => { cancelled = true; };
    }
    void apiDownload(contentPath ?? `/files/${assetId}/content`)
      .then((blob) => blob.arrayBuffer())
      .then((buffer) => parseModelBuffer(fileName, buffer))
      .then((parsed) => {
        owned = parsed;
        if (cancelled) {
          parsed.dispose();
          return;
        }
        setGeometry(parsed);
      })
      .catch(() => {
        if (!cancelled) setError(t.pvPreviewFailed);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
      if (owned) owned.dispose();
      setGeometry(null);
    };
  }, [assetId, fileName, contentPath, supported, webgl, attempt, t.pvPreviewFailed, t.pvPreviewUnsupported]);

  // Stable model list: an inline array would re-run the viewport reconciliation
  // on every parent render, and the stats callback would then feed a new render,
  // producing a permanent render loop while the section is open.
  const models = useMemo(
    () => (geometry
      ? [{
          id: 'manufacturing' as const,
          geometry,
          visible: true,
          color: 0xd7e0ec,
          opacity: 1,
          renderMode: 'solid' as const,
          position: { x: 0, y: 0, z: 0 },
          rotationY: 0,
          rotationX: 0,
        }]
      : []),
    [geometry],
  );

  // Frame the parsed mesh once it reaches the viewport. Without this the camera
  // keeps its origin-relative default and a real clinical mesh can sit off-frame.
  // Deferred one frame so the viewport's reconciliation effect has added the mesh.
  useEffect(() => {
    if (!geometry) return;
    const frame = requestAnimationFrame(() => handle.current?.fit());
    return () => cancelAnimationFrame(frame);
  }, [geometry]);

  if (!webgl) {
    return (
      <div className="relative h-[220px] overflow-hidden rounded-[var(--r-lg)] border border-[#24313f] bg-[#0b0f14]">
        <ViewerEmpty icon={VIEWER_ICONS.box} title={t.pvPreview} body={t.pvPreviewUnsupported} detail="WebGL" />
      </div>
    );
  }
  if (loading) return <div role="status"><Skeleton lines={4} /></div>;
  if (error || !geometry) {
    return (
      <div className="relative h-[220px] overflow-hidden rounded-[var(--r-lg)] border border-[#24313f] bg-[#0b0f14]">
        <ViewerEmpty
          icon={TriangleExclamationPoint}
          tone="err"
          title={t.pvPreviewFailed}
          body={fileName}
          detail={error ?? undefined}
          actions={(
            <ViewerAction primary icon={RotateCw} label={t.retry} onClick={() => setAttempt((a) => a + 1)} />
          )}
        />
      </div>
    );
  }

  return (
    <ViewerFrame
      label={fileName}
      toolbar={
        <ViewerToolbar label={t.toolbarCamera}>
          <ViewerToolGroup>
            <ViewerTool icon={VIEWER_ICONS.reset} label={t.reset} onClick={() => handle.current?.fit()} />
            <ViewerTool
              icon={VIEWER_ICONS.wireframe}
              label={t.renderWireframe}
              active={wireframe}
              onClick={() => {
                setWireframe((v) => !v);
                handle.current?.setWireframe(!wireframe);
              }}
            />
            <ViewerTool
              icon={VIEWER_ICONS.box}
              label={t.pvBoundingBox}
              active={box}
              onClick={() => setBox((v) => !v)}
            />
          </ViewerToolGroup>
        </ViewerToolbar>
      }
      footer={
        <>
          <span>{t.pvPreviewHonesty}</span>
          {stats ? (
            <span className="ms-auto flex flex-wrap items-center gap-1.5">
              <ViewerReadout label={t.triangles} value={stats.triangles.toLocaleString()} />
              {stats.box ? (
                <ViewerReadout label={t.pvBoundingBox} value={stats.box.map((n) => n.toFixed(1)).join(' × ')} />
              ) : null}
            </span>
          ) : null}
        </>
      }
    >
      <div className="relative h-[42dvh] min-h-[280px] w-full">
        <ModelViewport
          geometry={geometry}
          models={models}
          viewportLabel={fileName}
          boxIds={box ? ['manufacturing'] : null}
          onHandle={(h) => { handle.current = h; }}
          onStats={(s) => setStats({
            triangles: s.triangles,
            vertices: s.vertices,
            box: s.box ? [s.box.max.x - s.box.min.x, s.box.max.y - s.box.min.y, s.box.max.z - s.box.min.z] : null,
          })}
        />
      </div>
    </ViewerFrame>
  );
}
