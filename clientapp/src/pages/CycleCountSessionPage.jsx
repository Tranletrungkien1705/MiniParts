import React, { useEffect, useMemo, useState } from 'react';
import { api, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';
import { VersionHistoryDrawer } from '../components/AuditDiffComponents';

const VI_CC_STATUS = {
  Scheduled: ['Đã lên lịch', 'secondary'],
  Counting: ['Đang đếm mù', 'warning'],
  Submitted: ['Chờ đối soát', 'info'],
  Approved: ['Đã chốt sổ kho', 'success'],
  Rejected: ['Yêu cầu đếm lại', 'danger'],
};

function CcStatusBadge({ status }) {
  const [label, cls] = VI_CC_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

export function VarianceReconcileDrawer({ sessionIdOrNo, onClose, onUpdated, flash }) {
  const [detail, setDetail] = useState(null);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [countInputs, setCountInputs] = useState({});
  const [reasonInputs, setReasonInputs] = useState({});
  const [reconcileNote, setReconcileNote] = useState('');
  const [auditOpen, setAuditOpen] = useState(false);

  async function loadDetail() {
    if (!sessionIdOrNo) return;
    setLoading(true);
    try {
      const d = await api(`/api/v1/cycle-counts/sessions/${encodeURIComponent(sessionIdOrNo)}`);
      setDetail(d);
      const ci = {};
      const ri = {};
      (d?.lines || []).forEach((l) => {
        ci[l.sku] = l.countedQty;
        ri[l.sku] = l.reason || '';
      });
      setCountInputs(ci);
      setReasonInputs(ri);
      setReconcileNote(d?.note || '');
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadDetail();
  }, [sessionIdOrNo]);

  if (!sessionIdOrNo) return null;

  async function startBlindCount() {
    setBusy(true);
    try {
      await api(`/api/v1/cycle-counts/${encodeURIComponent(detail.countNo)}/start`, { method: 'POST' });
      flash(true, `Đã mở phiên đếm mù & khóa kệ kiểm kê cho ${detail.countNo}.`);
      await loadDetail();
      if (onUpdated) onUpdated();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  async function submitBlindCounts() {
    setBusy(true);
    try {
      const lines = (detail.lines || []).map((l) => ({
        sku: l.sku,
        countedQty: Number(countInputs[l.sku] ?? 0),
        reason: reasonInputs[l.sku] || '',
      }));
      await api(`/api/v1/cycle-counts/${encodeURIComponent(detail.countNo)}/submit-counts`, {
        method: 'POST',
        body: { lines, note: reconcileNote },
      });
      flash(true, `Đã nộp số liệu đếm mù ${detail.countNo} sang bước đối soát chênh lệch.`);
      await loadDetail();
      if (onUpdated) onUpdated();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  async function postVariance(approveFlag) {
    setBusy(true);
    try {
      await api(`/api/v1/cycle-counts/${encodeURIComponent(detail.countNo)}/post-variance`, {
        method: 'POST',
        body: {
          approve: approveFlag,
          approvedBy: 'Kế toán trưởng',
          note: reconcileNote || (approveFlag ? 'Chốt đối soát chênh lệch kiểm kê' : 'Yêu cầu kiểm đếm lại'),
        },
      });
      flash(
        true,
        approveFlag
          ? `Đã đối soát & hạch toán chênh lệch kiểm kê cho ${detail.countNo}.`
          : `Đã chuyển ${detail.countNo} sang trạng thái Yêu cầu đếm lại.`
      );
      await loadDetail();
      if (onUpdated) onUpdated();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  const editable = detail && (detail.status === 'Scheduled' || detail.status === 'Counting' || detail.status === 'Rejected');

  return (
    <>
      <Drawer
        title={detail ? `Đối soát Kiểm kê ${detail.countNo} (${detail.warehouseCode})` : `Phiên kiểm kê ${sessionIdOrNo}`}
        onClose={onClose}
        footer={
          detail && (
            <>
              <button type="button" className="btn ghost sm" onClick={() => setAuditOpen(true)}>
                Nhật ký Diff
              </button>
              <button type="button" className="btn gray sm" onClick={onClose}>
                Đóng
              </button>
              {detail.status === 'Scheduled' && (
                <button type="button" className="btn info sm" disabled={busy} onClick={startBlindCount}>
                  1. Bắt đầu đếm mù &amp; Khóa kệ
                </button>
              )}
              {editable && (
                <button type="button" className="btn sm" disabled={busy} onClick={submitBlindCounts}>
                  2. Nộp kết quả đếm
                </button>
              )}
              {detail.status === 'Submitted' && (
                <>
                  <button type="button" className="btn danger sm" disabled={busy} onClick={() => postVariance(false)}>
                    Yêu cầu đếm lại
                  </button>
                  <button type="button" className="btn success sm" disabled={busy} onClick={() => postVariance(true)}>
                    3. Chốt chênh lệch &amp; Hạch toán
                  </button>
                </>
              )}
            </>
          )
        }
      >
        {loading && !detail ? (
          <div className="muted">Đang tải chi tiết phiên kiểm kê...</div>
        ) : detail ? (
          <>
            <div className="dl">
              <div className="dl-item">
                <span className="k">Trạng thái phiên</span>
                <span className="v">
                  <CcStatusBadge status={detail.status} />
                </span>
              </div>
              <div className="dl-item">
                <span className="k">Phạm vi / Chế độ</span>
                <span className="v">
                  Nhóm {detail.abcScope === 'All' ? 'Tất cả' : detail.abcScope} ·{' '}
                  {detail.blindCount ? 'Đếm mù (ẩn tồn hệ thống)' : 'Hiện tồn hệ thống'}
                </span>
              </div>
              <div className="dl-item">
                <span className="k">Chênh lệch tồn</span>
                <span className="v tnum">
                  {detail.totalVarianceQty === null ? (
                    <span className="badge info">Đang ẩn khi đếm mù</span>
                  ) : (
                    <b style={{ color: detail.totalVarianceQty < 0 ? 'var(--err)' : detail.totalVarianceQty > 0 ? 'var(--ok)' : 'inherit' }}>
                      {detail.totalVarianceQty > 0 ? `+${detail.totalVarianceQty}` : detail.totalVarianceQty} ({fmtMoney(detail.totalVarianceValue)})
                    </b>
                  )}
                </span>
              </div>
              <div className="dl-item">
                <span className="k">Bút toán kế toán dự kiến</span>
                <span className="v">
                  {detail.totalVarianceQty === null
                    ? 'Chờ nộp số đếm'
                    : detail.totalVarianceQty < 0
                      ? 'Nợ 1381 / Có 156 (Hao hụt)'
                      : detail.totalVarianceQty > 0
                        ? 'Nợ 156 / Có 3381 (Kiểm kê thừa)'
                        : 'Cân bằng (Không phát sinh)'}
                </span>
              </div>
            </div>

            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Phụ tùng / Kệ Bin</th>
                    <th className="right">Tồn sổ sách</th>
                    <th className="right">Thực đếm</th>
                    <th className="right">Chênh lệch</th>
                    <th>Nguyên nhân</th>
                  </tr>
                </thead>
                <tbody>
                  {(detail.lines || []).map((l) => (
                    <tr key={l.id}>
                      <td>
                        <b className="mono">{l.sku}</b> · <span className="muted">{l.locationBin || '—'}</span>
                        <div className="muted">{l.partName}</div>
                      </td>
                      <td className="right tnum">{l.systemQty === null ? '•••' : l.systemQty}</td>
                      <td className="right">
                        {editable ? (
                          <input
                            type="number"
                            min="0"
                            value={countInputs[l.sku] ?? l.countedQty}
                            onChange={(e) => setCountInputs({ ...countInputs, [l.sku]: Number(e.target.value) })}
                            style={{ width: 78, textAlign: 'right' }}
                          />
                        ) : (
                          <b>{l.countedQty}</b>
                        )}
                      </td>
                      <td className="right tnum">
                        {l.varianceQty === null ? (
                          '•••'
                        ) : (
                          <b style={{ color: l.varianceQty < 0 ? 'var(--err)' : l.varianceQty > 0 ? 'var(--ok)' : 'inherit' }}>
                            {l.varianceQty > 0 ? `+${l.varianceQty}` : l.varianceQty}
                          </b>
                        )}
                      </td>
                      <td>
                        {editable ? (
                          <input
                            value={reasonInputs[l.sku] || ''}
                            onChange={(e) => setReasonInputs({ ...reasonInputs, [l.sku]: e.target.value })}
                            placeholder="Nhập nguyên nhân chênh lệch..."
                          />
                        ) : (
                          l.reason || '—'
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div style={{ marginTop: 12 }}>
              <label>Ghi chú biên bản đối soát kiểm kê</label>
              <input
                value={reconcileNote}
                onChange={(e) => setReconcileNote(e.target.value)}
                placeholder="Ghi chú kiểm kê / lý do duyệt chênh lệch..."
              />
            </div>
          </>
        ) : null}
      </Drawer>

      <VersionHistoryDrawer
        open={auditOpen}
        onClose={() => setAuditOpen(false)}
        entityType="CycleCount"
        entityId={detail?.countNo || sessionIdOrNo}
        title={`Nhật ký đối soát kiểm kê · ${detail?.countNo || sessionIdOrNo}`}
        flash={flash}
      />
    </>
  );
}

export function CycleCountSessionPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [q, setQ] = useState('');
  const [activeCountNo, setActiveCountNo] = useState(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({
    warehouseCode: 'KHO-PT01',
    abcScope: 'A',
    blindCount: true,
    note: 'Kiểm kê mù định kỳ',
  });

  async function load() {
    try {
      const qs = statusFilter ? `?status=${encodeURIComponent(statusFilter)}` : '';
      const [ccRes, whRes] = await Promise.all([
        api(`/api/v1/cycle-counts/sessions${qs}`),
        api('/api/v1/master/warehouses'),
      ]);
      setItems(ccRes?.items || []);
      setWarehouses(whRes?.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [statusFilter]);

  const filtered = useMemo(() => {
    const kw = q.trim().toLowerCase();
    return items.filter(
      (c) => !kw || `${c.countNo} ${c.warehouseCode} ${c.note || ''}`.toLowerCase().includes(kw)
    );
  }, [items, q]);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Phien Kiem ke va Doi soat Chenh lech',
              ['Số phiếu', 'Kho', 'Nhóm ABC', 'Đếm mù', 'Số dòng', 'Chênh lệch SL', 'Giá trị lệch', 'Trạng thái'],
              filtered.map((c) => [
                c.countNo,
                c.warehouseCode,
                c.abcScope,
                c.blindCount ? 'Có' : 'Không',
                c.lineCount,
                c.totalVarianceQty,
                c.totalVarianceValue,
                VI_CC_STATUS[c.status]?.[0] || c.status,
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
              'BIEN BAN KIEM KE MU & DOI SOAT CHENH LECH',
              ['Số phiếu', 'Kho', 'Nhóm ABC', 'Chênh lệch SL', 'Giá trị lệch', 'Trạng thái'],
              filtered.map((c) => [
                c.countNo,
                c.warehouseCode,
                c.abcScope,
                c.totalVarianceQty,
                fmtMoney(c.totalVarianceValue),
                VI_CC_STATUS[c.status]?.[0] || c.status,
              ])
            )
          }
        >
          In / Tải PDF
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo phiên kiểm kê mù
        </button>
      </>
    );
  }, [filtered]);

  const pag = usePagination(filtered, 15);

  async function createSession(e) {
    e.preventDefault();
    try {
      const res = await api('/api/v1/cycle-counts/sessions', { method: 'POST', body: form });
      setCreateOpen(false);
      flash(true, `Đã tạo phiên kiểm kê ${res.CountNo || res.countNo}.`);
      await load();
      if (res.CountNo || res.countNo) setActiveCountNo(res.CountNo || res.countNo);
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi" onClick={() => setStatusFilter('')}>
          <div className="kpi-top">
            <span className="kpi-label">Tổng phiên kiểm kê</span>
          </div>
          <div className="kpi-val">{items.length}</div>
          <div className="kpi-sub">Xem tất cả phiên</div>
        </div>
        <div className="kpi" onClick={() => setStatusFilter('Counting')}>
          <div className="kpi-top">
            <span className="kpi-label">Đang đếm mù &amp; Khóa kệ</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.status === 'Counting').length}</div>
          <div className="kpi-sub">Ẩn tồn sổ sách</div>
        </div>
        <div className="kpi" onClick={() => setStatusFilter('Submitted')}>
          <div className="kpi-top">
            <span className="kpi-label">Chờ đối soát chênh lệch</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.status === 'Submitted').length}</div>
          <div className="kpi-sub">Cần Kế toán/Quản kho chốt</div>
        </div>
        <div className="kpi" onClick={() => setStatusFilter('Approved')}>
          <div className="kpi-top">
            <span className="kpi-label">Đã chốt &amp; hạch toán</span>
          </div>
          <div className="kpi-val">{items.filter((x) => x.status === 'Approved').length}</div>
          <div className="kpi-sub">TK 1381 / 156 / 3381</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm số phiếu / Kho / Ghi chú</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: CC-2603, KHO-PT01..." />
        </div>
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Trạng thái phiên kiểm kê</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="Scheduled">Đã lên lịch</option>
            <option value="Counting">Đang đếm mù</option>
            <option value="Submitted">Chờ đối soát</option>
            <option value="Approved">Đã chốt sổ kho</option>
            <option value="Rejected">Yêu cầu đếm lại</option>
          </select>
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Làm mới
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu</th>
                <th>Kho / Phạm vi ABC</th>
                <th>Chế độ đếm</th>
                <th className="right">Số dòng SKU</th>
                <th className="right">Chênh lệch SL</th>
                <th className="right">Giá trị chênh lệch</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((c) => (
                <tr key={c.id} {...rd(c, () => setActiveCountNo(c.countNo))}>
                  <td className="mono">
                    <b>{c.countNo}</b>
                    {c.note && <div className="muted">{c.note}</div>}
                  </td>
                  <td>
                    <b className="mono">{c.warehouseCode}</b> · Nhóm <b>{c.abcScope === 'All' ? 'Tất cả' : c.abcScope}</b>
                  </td>
                  <td>
                    {c.blindCount ? <span className="badge info">Đếm mù</span> : <span className="badge secondary">Kiểm đếm thường</span>}
                  </td>
                  <td className="right tnum">{c.lineCount}</td>
                  <td className="right tnum">
                    <b style={{ color: c.totalVarianceQty < 0 ? 'var(--err)' : c.totalVarianceQty > 0 ? 'var(--ok)' : 'inherit' }}>
                      {c.totalVarianceQty > 0 ? `+${c.totalVarianceQty}` : c.totalVarianceQty}
                    </b>
                  </td>
                  <td className="right tnum">{fmtMoney(c.totalVarianceValue)}</td>
                  <td className="mono">{fmtDT(c.createdAt)}</td>
                  <td>
                    <CcStatusBadge status={c.status} />
                  </td>
                </tr>
              ))}
              {pag.paged.length === 0 && (
                <tr>
                  <td colSpan={8} className="muted">
                    Chưa có phiên kiểm kê nào khớp điều kiện lọc.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      <VarianceReconcileDrawer
        sessionIdOrNo={activeCountNo}
        onClose={() => setActiveCountNo(null)}
        onUpdated={load}
        flash={flash}
      />

      {createOpen && (
        <Modal
          title="Tạo phiên kiểm kê chu kỳ mới"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="ccSessionForm" className="btn sm">
                Tạo phiên kiểm kê
              </button>
            </>
          }
        >
          <form id="ccSessionForm" onSubmit={createSession}>
            <div style={{ marginBottom: 10 }}>
              <label>Kho kiểm kê</label>
              <select value={form.warehouseCode} onChange={(e) => setForm({ ...form, warehouseCode: e.target.value })}>
                {warehouses.map((w) => (
                  <option key={w.code} value={w.code}>
                    {w.code} — {w.name}
                  </option>
                ))}
                <option value="ALL">Tất cả kho</option>
              </select>
            </div>
            <div style={{ marginBottom: 10 }}>
              <label>Phạm vi nhóm phân loại ABC</label>
              <select value={form.abcScope} onChange={(e) => setForm({ ...form, abcScope: e.target.value })}>
                <option value="All">Tất cả (A, B, C)</option>
                <option value="A">Nhóm A (Giá trị cao)</option>
                <option value="B">Nhóm B (Giá trị trung bình)</option>
                <option value="C">Nhóm C (Tiêu hao thấp)</option>
              </select>
            </div>
            <div style={{ marginBottom: 10 }}>
              <label>Ghi chú phiên kiểm kê</label>
              <input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} />
            </div>
            <label className="row" style={{ cursor: 'pointer' }}>
              <input type="checkbox" checked={form.blindCount} onChange={(e) => setForm({ ...form, blindCount: e.target.checked })} />
              <span>Chế độ đếm mù (khóa kệ Bin &amp; ẩn tồn sổ sách)</span>
            </label>
          </form>
        </Modal>
      )}
    </>
  );
}

export default CycleCountSessionPage;
