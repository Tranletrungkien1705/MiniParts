import React, { useEffect, useMemo, useState } from 'react';
import { api, fmtDT } from '../api';
import { Modal } from './UiComponents';
import { VinaAuditDiffDrawer, computeVinaFieldDiffs } from '../vinacore-ui/index.js';

const CHANGE_BADGE = {
  changed: ['Đã sửa', 'warning'],
  Changed: ['Đã sửa', 'warning'],
  added: ['Thêm mới', 'success'],
  Added: ['Thêm mới', 'success'],
  removed: ['Đã xóa', 'danger'],
  Removed: ['Đã xóa', 'danger'],
  unchanged: ['Giữ nguyên', 'secondary'],
};

function fmtVal(val) {
  if (val === null || val === undefined || val === '') return '—';
  if (typeof val === 'boolean') return val ? 'Có' : 'Không';
  if (typeof val === 'number') return val.toLocaleString('vi-VN');
  if (typeof val === 'string') return val;
  try {
    return JSON.stringify(val);
  } catch (err) {
    console.warn('[MiniParts] Diff value stringify fallback:', err);
    return String(val);
  }
}

export function FieldDiffTable({ before = {}, after = {}, changes = null, fieldLabels = {}, changedOnly = true }) {
  const rows = useMemo(() => {
    if (Array.isArray(changes) && changes.length > 0 && changedOnly) {
      return changes.map((c) => ({
        key: c.field,
        label: c.label || fieldLabels[c.field] || c.field,
        beforeText: fmtVal(c.beforeValue),
        afterText: fmtVal(c.afterValue),
        status: String(c.changeType || 'changed').toLowerCase(),
      }));
    }
    const all = computeVinaFieldDiffs(before, after, fieldLabels);
    return changedOnly ? all.filter((d) => d.status !== 'unchanged') : all;
  }, [before, after, changes, fieldLabels, changedOnly]);

  if (rows.length === 0) {
    return (
      <div className="muted" style={{ padding: 14, textAlign: 'center', border: '1px dashed var(--border)', borderRadius: 10 }}>
        Không có trường dữ liệu nào thay đổi giữa phiên bản Trước và Sau.
      </div>
    );
  }

  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Trường dữ liệu</th>
            <th>Giá trị trước (Before)</th>
            <th>Giá trị sau (After)</th>
            <th>Loại thay đổi</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => {
            const [lbl, cls] = CHANGE_BADGE[r.status] || ['Đã sửa', 'warning'];
            return (
              <tr key={r.key}>
                <td>
                  <b>{r.label}</b>
                  <div className="muted mono">{r.key}</div>
                </td>
                <td style={{ background: r.status !== 'unchanged' ? '#fef2f2' : 'transparent', color: r.status !== 'unchanged' ? '#991b1b' : 'inherit' }}>
                  <span className="mono" style={{ textDecoration: r.status === 'removed' ? 'line-through' : 'none' }}>
                    {r.beforeText}
                  </span>
                </td>
                <td style={{ background: r.status !== 'unchanged' ? '#ecfdf5' : 'transparent', color: r.status !== 'unchanged' ? '#065f46' : 'inherit' }}>
                  <b className="mono">{r.afterText}</b>
                </td>
                <td>
                  <span className={`badge ${cls}`}>{lbl}</span>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

export function BeforeAfterDiff({ before = {}, after = {} }) {
  return (
    <div className="vc-diff-json-grid">
      <div className="vc-diff-json-pane is-before">
        <div className="vc-diff-json-lbl">Trạng thái trước (Before)</div>
        <pre>{JSON.stringify(before ?? {}, null, 2)}</pre>
      </div>
      <div className="vc-diff-json-pane is-after">
        <div className="vc-diff-json-lbl">Trạng thái sau (After)</div>
        <pre>{JSON.stringify(after ?? {}, null, 2)}</pre>
      </div>
    </div>
  );
}

export function AuditDiffViewer({ entry, fieldLabels = {}, onPreviewRestore, previewBusy = false }) {
  const [changedOnly, setChangedOnly] = useState(true);
  const [viewMode, setViewMode] = useState('table'); // table | json

  if (!entry) {
    return (
      <div className="card muted" style={{ textAlign: 'center', padding: 28 }}>
        Chọn một bản ghi kiểm toán để xem chi tiết chênh lệch từng trường (Before / After).
      </div>
    );
  }

  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <div className="card-header">
        <div>
          <div className="muted">
            {entry.entityType} · <span className="mono">{entry.entityId}</span>
          </div>
          <h3 className="card-title">{entry.actionLabel || entry.action}</h3>
        </div>
        <div className="row">
          {typeof onPreviewRestore === 'function' && (
            <button
              type="button"
              className="btn ghost sm"
              disabled={previewBusy}
              onClick={() => onPreviewRestore(entry)}
            >
              {previewBusy ? 'Đang đối chiếu...' : 'Xem trước khôi phục'}
            </button>
          )}
        </div>
      </div>

      <div className="dl" style={{ marginBottom: 12 }}>
        <div className="dl-item">
          <span className="k">Người thực hiện</span>
          <span className="v">
            {entry.actor} <span className="badge secondary">{entry.actorRole}</span>
          </span>
        </div>
        <div className="dl-item">
          <span className="k">Thời điểm (UTC/VN)</span>
          <span className="v mono">{fmtDT(entry.createdAtUtc)}</span>
        </div>
        <div className="dl-item">
          <span className="k">Số trường biến động</span>
          <span className="v">
            <span className="badge info">{entry.changedFieldCount ?? (entry.changes?.length || 0)} trường</span>
          </span>
        </div>
        {entry.note && (
          <div className="dl-item">
            <span className="k">Ghi chú nghiệp vụ</span>
            <span className="v">{entry.note}</span>
          </div>
        )}
      </div>

      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
        <label className="row" style={{ margin: 0, cursor: 'pointer' }}>
          <input type="checkbox" checked={changedOnly} onChange={(e) => setChangedOnly(e.target.checked)} />
          <span>Chỉ hiện trường thay đổi</span>
        </label>
        <div className="row">
          <button
            type="button"
            className={`btn xs ${viewMode === 'table' ? '' : 'ghost'}`}
            onClick={() => setViewMode('table')}
          >
            Bảng so sánh trường
          </button>
          <button
            type="button"
            className={`btn xs ${viewMode === 'json' ? '' : 'ghost'}`}
            onClick={() => setViewMode('json')}
          >
            So sánh JSON Trước/Sau
          </button>
        </div>
      </div>

      {viewMode === 'table' ? (
        <FieldDiffTable
          before={entry.before}
          after={entry.after}
          changes={entry.changes}
          fieldLabels={fieldLabels}
          changedOnly={changedOnly}
        />
      ) : (
        <BeforeAfterDiff before={entry.before} after={entry.after} />
      )}
    </div>
  );
}

export function VersionHistoryDrawer({
  open,
  onClose,
  entityType,
  entityId,
  title,
  subtitle,
  flash,
}) {
  const [loading, setLoading] = useState(false);
  const [entries, setEntries] = useState([]);
  const [fieldLabels, setFieldLabels] = useState({});
  const [restorePreview, setRestorePreview] = useState(null);

  useEffect(() => {
    if (!open || !entityType || !entityId) return;
    let alive = true;
    setLoading(true);
    api(
      `/api/v1/audit-trail?entityType=${encodeURIComponent(entityType)}&entityId=${encodeURIComponent(entityId)}&pageSize=30`
    )
      .then((res) => {
        if (!alive) return;
        setEntries(res?.items || []);
        setFieldLabels(res?.fieldLabels || {});
      })
      .catch((err) => {
        if (alive && err?.message !== 'AUTH_REQUIRED' && flash) {
          flash(false, err?.message || 'Không tải được lịch sử thay đổi.');
        }
      })
      .finally(() => {
        if (alive) setLoading(false);
      });
    return () => {
      alive = false;
    };
  }, [open, entityType, entityId, flash]);

  async function openRestorePreview(entryId) {
    try {
      const res = await api(`/api/v1/audit-trail/${entryId}/restore-preview`, { method: 'POST' });
      setRestorePreview(res);
    } catch (err) {
      if (err?.message !== 'AUTH_REQUIRED' && flash) flash(false, err?.message || 'Lỗi đối chiếu khôi phục.');
    }
  }

  const latest = entries[0];

  return (
    <>
      <VinaAuditDiffDrawer
        open={open}
        onClose={onClose}
        title={title || `Lịch sử thay đổi · ${entityId || ''}`}
        subtitle={
          loading
            ? 'Đang tải lịch sử kiểm toán từ máy chủ...'
            : entries.length === 0
              ? 'Chưa ghi nhận biến động cấp trường nào cho đối tượng này.'
              : subtitle || `${entityType} · ${entries.length} phiên bản kiểm toán`
        }
        entries={entries}
        fieldLabels={fieldLabels}
      />

      {open && latest && !loading && (
        <div
          style={{
            position: 'fixed',
            bottom: 16,
            left: 16,
            zIndex: 1300,
          }}
        >
          <button
            type="button"
            className="btn info sm"
            onClick={() => openRestorePreview(latest.id)}
          >
            Xem trước khôi phục bản #{latest.id}
          </button>
        </div>
      )}

      {restorePreview && (
        <Modal
          title={`Đối chiếu khôi phục — ${restorePreview.entityType} (${restorePreview.entityId})`}
          onClose={() => setRestorePreview(null)}
          footer={
            <button type="button" className="btn gray sm" onClick={() => setRestorePreview(null)}>
              Đóng
            </button>
          }
        >
          {restorePreview.warning && (
            <div className="flash err" style={{ marginBottom: 12 }}>
              <span>{restorePreview.warning}</span>
            </div>
          )}
          <div className="dl">
            <div className="dl-item">
              <span className="k">Mốc kiểm toán gốc</span>
              <span className="v">#{restorePreview.entryId} · {restorePreview.actionLabel}</span>
            </div>
            <div className="dl-item">
              <span className="k">Khả năng khôi phục</span>
              <span className="v">
                {restorePreview.canRestore ? (
                  <span className="badge success">Sẵn sàng đối chiếu khôi phục ({restorePreview.changedFieldCount} trường khác biệt)</span>
                ) : (
                  <span className="badge warning">Chỉ xem đối chiếu</span>
                )}
              </span>
            </div>
          </div>
          <FieldDiffTable
            before={restorePreview.currentState}
            after={restorePreview.targetState}
            changes={restorePreview.restoreDiffs}
            fieldLabels={restorePreview.fieldLabels}
            changedOnly={true}
          />
        </Modal>
      )}
    </>
  );
}
