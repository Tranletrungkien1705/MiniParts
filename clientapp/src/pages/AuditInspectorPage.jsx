import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtDT } from '../api';
import { Modal, PaginationBar, rd } from '../components/UiComponents';
import { AuditDiffViewer, FieldDiffTable } from '../components/AuditDiffComponents';
import { VinaAuditDiffDrawer } from '../vinacore-ui/index.js';

const ENTITY_TYPE_LABELS = {
  Part: 'Phụ tùng OEM',
  ReorderRule: 'Quy tắc tái đặt ROP',
  CycleCount: 'Kiểm kê chu kỳ',
  PurchaseOrder: 'Đơn mua hàng NCC',
};

export function AuditInspectorPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [entityTypes, setEntityTypes] = useState([]);
  const [fieldLabels, setFieldLabels] = useState({});
  const [entityType, setEntityType] = useState('');
  const [entityId, setEntityId] = useState('');
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [total, setTotal] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [selected, setSelected] = useState(null);
  const [drawerState, setDrawerState] = useState({ open: false, title: '', subtitle: '', entries: [] });
  const [restorePreview, setRestorePreview] = useState(null);
  const [previewBusy, setPreviewBusy] = useState(false);

  async function load(targetPage = page, targetSize = pageSize) {
    try {
      const qs = new URLSearchParams();
      if (entityType) qs.set('entityType', entityType);
      if (entityId.trim()) qs.set('entityId', entityId.trim());
      if (q.trim()) qs.set('q', q.trim());
      qs.set('page', String(targetPage));
      qs.set('pageSize', String(targetSize));

      const res = await api(`/api/v1/audit-trail?${qs.toString()}`);
      const list = res?.items || [];
      setItems(list);
      setEntityTypes(res?.entityTypes || []);
      setFieldLabels(res?.fieldLabels || {});
      setTotal(res?.totalCount || list.length);
      setTotalPages(res?.totalPages || 1);
      if (list.length > 0 && (!selected || !list.some((x) => x.id === selected.id))) {
        setSelected(list[0]);
      }
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load(page, pageSize);
  }, [page, pageSize, entityType]);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Nhat ky Kiem toan Thay doi Du lieu',
              ['ID', 'Phân hệ', 'Mã chứng từ', 'Thao tác', 'Người thực hiện', 'Vai trò', 'Số trường đổi', 'Thời gian'],
              items.map((x) => [
                x.id,
                ENTITY_TYPE_LABELS[x.entityType] || x.entityType,
                x.entityId,
                x.actionLabel,
                x.actor,
                x.actorRole,
                x.changedFieldCount,
                fmtDT(x.createdAtUtc),
              ])
            )
          }
        >
          Xuất Excel (.xlsx)
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'NHAT KY KIEM TOAN THAY DOI CAP TRUONG',
              ['ID', 'Đối tượng', 'Mã', 'Hành động', 'Người thao tác', 'Trường đổi', 'Thời gian'],
              items.map((x) => [
                x.id,
                ENTITY_TYPE_LABELS[x.entityType] || x.entityType,
                x.entityId,
                x.actionLabel,
                x.actor,
                `${x.changedFieldCount} trường`,
                fmtDT(x.createdAtUtc),
              ])
            )
          }
        >
          In / Tải PDF
        </button>
        <button type="button" className="btn sm" onClick={() => load(1, pageSize)}>
          Làm mới nhật ký
        </button>
      </>
    );
  }, [items, pageSize]);

  async function openEntryDrawer(entry) {
    setSelected(entry);
    try {
      const res = await api(`/api/v1/audit-trail/${entry.id}/diff`);
      setDrawerState({
        open: true,
        title: `${ENTITY_TYPE_LABELS[entry.entityType] || entry.entityType} · ${entry.entityId}`,
        subtitle: entry.entityLabel || entry.actionLabel,
        entries: res?.history || [res?.entry || entry],
      });
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function handleRestorePreview(entry) {
    setPreviewBusy(true);
    try {
      const res = await api(`/api/v1/audit-trail/${entry.id}/restore-preview`, { method: 'POST' });
      setRestorePreview(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setPreviewBusy(false);
    }
  }

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi" onClick={() => setEntityType('')}>
          <div className="kpi-top">
            <span className="kpi-label">Tổng nhật ký kiểm toán</span>
          </div>
          <div className="kpi-val">{total}</div>
          <div className="kpi-sub">Lưu vết bất biến Trước / Sau</div>
        </div>
        <div className="kpi" onClick={() => setEntityType('Part')}>
          <div className="kpi-top">
            <span className="kpi-label">Biến động Phụ tùng</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.entityType === 'Part').length}</div>
          <div className="kpi-sub">Lọc nhanh theo Phụ tùng OEM</div>
        </div>
        <div className="kpi" onClick={() => setEntityType('ReorderRule')}>
          <div className="kpi-top">
            <span className="kpi-label">Quy tắc tái đặt ROP</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.entityType === 'ReorderRule').length}</div>
          <div className="kpi-sub">Lọc nhanh theo Min / ROP / Max</div>
        </div>
        <div className="kpi" onClick={() => setEntityType('CycleCount')}>
          <div className="kpi-top">
            <span className="kpi-label">Kiểm kê &amp; Chốt hao hụt</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.entityType === 'CycleCount').length}</div>
          <div className="kpi-sub">Lọc nhanh theo phiên kiểm kê</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Loại đối tượng</label>
          <select
            value={entityType}
            onChange={(e) => {
              setPage(1);
              setEntityType(e.target.value);
            }}
          >
            <option value="">Tất cả phân hệ</option>
            {Array.from(new Set(['Part', 'ReorderRule', 'CycleCount', 'PurchaseOrder', ...entityTypes])).map((t) => (
              <option key={t} value={t}>
                {ENTITY_TYPE_LABELS[t] || t}
              </option>
            ))}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 200 }}>
          <label>Mã đối tượng (SKU / Số phiếu)</label>
          <input
            value={entityId}
            onChange={(e) => setEntityId(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && load(1, pageSize)}
            placeholder="VD: PT-BRAKE-PAD, CC-..."
          />
        </div>
        <div className="f-item">
          <label>Từ khóa / Người thao tác / Ghi chú</label>
          <input
            value={q}
            onChange={(e) => setQ(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && load(1, pageSize)}
            placeholder="Tìm theo tên người dùng, thao tác, nội dung..."
          />
        </div>
        <button
          type="button"
          className="btn sm"
          onClick={() => {
            setPage(1);
            load(1, pageSize);
          }}
        >
          Tra cứu nhật ký
        </button>
      </div>

      <div className="charts-grid" style={{ alignItems: 'start' }}>
        <div className="card" style={{ padding: 0, marginBottom: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Thời điểm</th>
                  <th>Đối tượng</th>
                  <th>Hành động</th>
                  <th>Người thực hiện</th>
                  <th className="right">Thay đổi</th>
                  <th className="right">Chi tiết</th>
                </tr>
              </thead>
              <tbody>
                {items.map((x) => (
                  <tr
                    key={x.id}
                    {...rd(x, () => setSelected(x))}
                    style={{ background: selected?.id === x.id ? 'var(--brand-soft)' : undefined }}
                  >
                    <td className="mono">{fmtDT(x.createdAtUtc)}</td>
                    <td>
                      <span className="badge secondary">{ENTITY_TYPE_LABELS[x.entityType] || x.entityType}</span>
                      <div className="mono" style={{ marginTop: 3 }}>
                        <b>{x.entityId}</b>
                      </div>
                    </td>
                    <td>
                      <b>{x.actionLabel}</b>
                      {x.note && <div className="muted">{x.note}</div>}
                    </td>
                    <td>
                      {x.actor}
                      <div className="muted">{x.actorRole}</div>
                    </td>
                    <td className="right">
                      <span className="badge info">{x.changedFieldCount} trường</span>
                    </td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <button type="button" className="btn xs ghost" onClick={() => openEntryDrawer(x)}>
                        Ngăn kéo Diff
                      </button>
                    </td>
                  </tr>
                ))}
                {items.length === 0 && (
                  <tr>
                    <td colSpan={6} className="muted">
                      Chưa có nhật ký kiểm toán khớp điều kiện tìm kiếm.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          <PaginationBar
            page={page}
            totalPages={totalPages}
            total={total}
            pageSize={pageSize}
            onPageChange={setPage}
            onPageSizeChange={(sz) => {
              setPageSize(sz);
              setPage(1);
            }}
          />
        </div>

        <AuditDiffViewer
          entry={selected}
          fieldLabels={fieldLabels}
          onPreviewRestore={handleRestorePreview}
          previewBusy={previewBusy}
        />
      </div>

      <VinaAuditDiffDrawer
        open={drawerState.open}
        onClose={() => setDrawerState((s) => ({ ...s, open: false }))}
        title={drawerState.title}
        subtitle={drawerState.subtitle}
        entries={drawerState.entries}
        fieldLabels={fieldLabels}
      />

      {restorePreview && (
        <Modal
          title={`Xem trước khôi phục — ${restorePreview.entityType} (${restorePreview.entityId})`}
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
              <span className="k">Bản ghi kiểm toán</span>
              <span className="v">#{restorePreview.entryId} · {restorePreview.actionLabel}</span>
            </div>
            <div className="dl-item">
              <span className="k">Số trường sẽ hoàn nguyên</span>
              <span className="v">
                <span className={`badge ${restorePreview.canRestore ? 'success' : 'warning'}`}>
                  {restorePreview.changedFieldCount} trường khác biệt với hiện tại
                </span>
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

export default AuditInspectorPage;
