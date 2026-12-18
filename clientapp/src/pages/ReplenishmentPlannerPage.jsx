import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportCurrentTable, fmtMoney } from '../api';
import { Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';
import { VersionHistoryDrawer } from '../components/AuditDiffComponents';
import { VinaFloatingBulkBar } from '../vinacore-ui/index.js';

const URGENCY_MAP = {
  Critical: ['Khẩn cấp (Hết / dưới Min)', 'danger'],
  High: ['Ưu tiên cao (≤ Min)', 'warning'],
  Medium: ['Chạm điểm đặt lại (ROP)', 'info'],
  Normal: ['An toàn', 'success'],
};

export function ReorderRulesModal({ open, onClose, onSaved, flash }) {
  const [rules, setRules] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [q, setQ] = useState('');
  const [drafts, setDrafts] = useState({});
  const [saving, setSaving] = useState(false);
  const [historySku, setHistorySku] = useState(null);

  async function loadRules() {
    try {
      const [res, supRes] = await Promise.all([
        api('/api/v1/reorder-points'),
        api('/api/v1/master/suppliers'),
      ]);
      const items = res?.items || [];
      setRules(items);
      setSuppliers(supRes?.items || []);
      const init = {};
      items.forEach((it) => {
        init[it.sku] = {
          minStock: it.minStock,
          reorderPoint: it.reorderPoint,
          maxStock: it.maxStock,
          safetyStock: it.safetyStock,
          leadTimeDays: it.leadTimeDays,
          preferredSupplierCode: it.preferredSupplierCode || 'NCC-MOBIS',
          abcClass: it.abcClass || 'B',
        };
      });
      setDrafts(init);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    if (open) loadRules();
  }, [open]);

  const filtered = useMemo(() => {
    const kw = q.trim().toLowerCase();
    return rules.filter(
      (r) => !kw || `${r.sku} ${r.name} ${r.preferredSupplierCode || ''}`.toLowerCase().includes(kw)
    );
  }, [rules, q]);

  const pag = usePagination(filtered, 15);

  const dirtyItems = useMemo(() => {
    return rules
      .filter((r) => {
        const d = drafts[r.sku];
        if (!d) return false;
        return (
          Number(d.minStock) !== Number(r.minStock) ||
          Number(d.reorderPoint) !== Number(r.reorderPoint) ||
          Number(d.maxStock) !== Number(r.maxStock) ||
          Number(d.safetyStock) !== Number(r.safetyStock) ||
          Number(d.leadTimeDays) !== Number(r.leadTimeDays) ||
          (d.preferredSupplierCode || '') !== (r.preferredSupplierCode || '') ||
          d.abcClass !== r.abcClass
        );
      })
      .map((r) => {
        const d = drafts[r.sku];
        return {
          sku: r.sku,
          minStock: Number(d.minStock),
          reorderPoint: Number(d.reorderPoint),
          maxStock: Number(d.maxStock),
          safetyStock: Number(d.safetyStock),
          leadTimeDays: Number(d.leadTimeDays),
          preferredSupplierCode: d.preferredSupplierCode,
          abcClass: d.abcClass,
        };
      });
  }, [rules, drafts]);

  async function saveAllChanges() {
    if (dirtyItems.length === 0) {
      flash(true, 'Không có thay đổi quy tắc tái đặt nào cần lưu.');
      return;
    }
    setSaving(true);
    try {
      const res = await api('/api/v1/reorder-points', {
        method: 'PUT',
        body: { items: dirtyItems },
      });
      flash(true, `Đã cập nhật quy tắc định mức ROP cho ${res.updatedCount} mã phụ tùng (đã ghi nhật ký kiểm toán).`);
      await loadRules();
      if (onSaved) onSaved();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setSaving(false);
    }
  }

  if (!open) return null;

  return (
    <>
      <Modal
        title="Thiết lập Quy tắc Tái đặt hàng (Min / ROP / Max / Lead Time)"
        onClose={onClose}
        footer={
          <>
            <span className="muted" style={{ marginRight: 'auto' }}>
              Đang sửa: <b>{dirtyItems.length}</b> mã
            </span>
            <button type="button" className="btn gray sm" onClick={onClose}>
              Đóng
            </button>
            <button
              type="button"
              className="btn sm"
              disabled={saving || dirtyItems.length === 0}
              onClick={saveAllChanges}
            >
              {saving ? 'Đang lưu...' : `Lưu ${dirtyItems.length} quy tắc ROP`}
            </button>
          </>
        }
      >
        <div className="filter-bar" style={{ marginBottom: 12 }}>
          <div className="f-item">
            <label>Tìm mã phụ tùng / Tên / Nhà cung cấp</label>
            <input
              value={q}
              onChange={(e) => setQ(e.target.value)}
              placeholder="VD: PT-BRAKE-PAD, NCC-MOBIS..."
            />
          </div>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã / Tên phụ tùng</th>
                <th>NCC ưu tiên</th>
                <th>ABC</th>
                <th className="right">Min</th>
                <th className="right">ROP</th>
                <th className="right">Max</th>
                <th className="right">An toàn</th>
                <th className="right">Lead (ngày)</th>
                <th className="right">Lịch sử</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((r) => {
                const d = drafts[r.sku] || r;
                return (
                  <tr key={r.sku}>
                    <td>
                      <b className="mono">{r.sku}</b>
                      <div className="muted">{r.name}</div>
                    </td>
                    <td>
                      <select
                        value={d.preferredSupplierCode || ''}
                        onChange={(e) =>
                          setDrafts((prev) => ({
                            ...prev,
                            [r.sku]: { ...d, preferredSupplierCode: e.target.value },
                          }))
                        }
                        style={{ minWidth: 115 }}
                      >
                        {suppliers.map((s) => (
                          <option key={s.code} value={s.code}>
                            {s.code}
                          </option>
                        ))}
                      </select>
                    </td>
                    <td>
                      <select
                        value={d.abcClass || 'B'}
                        onChange={(e) =>
                          setDrafts((prev) => ({
                            ...prev,
                            [r.sku]: { ...d, abcClass: e.target.value },
                          }))
                        }
                        style={{ width: 64 }}
                      >
                        <option value="A">A</option>
                        <option value="B">B</option>
                        <option value="C">C</option>
                      </select>
                    </td>
                    <td className="right">
                      <input
                        type="number"
                        min="0"
                        value={d.minStock}
                        onChange={(e) =>
                          setDrafts((prev) => ({ ...prev, [r.sku]: { ...d, minStock: e.target.value } }))
                        }
                        style={{ width: 68, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right">
                      <input
                        type="number"
                        min="0"
                        value={d.reorderPoint}
                        onChange={(e) =>
                          setDrafts((prev) => ({ ...prev, [r.sku]: { ...d, reorderPoint: e.target.value } }))
                        }
                        style={{ width: 68, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right">
                      <input
                        type="number"
                        min="0"
                        value={d.maxStock}
                        onChange={(e) =>
                          setDrafts((prev) => ({ ...prev, [r.sku]: { ...d, maxStock: e.target.value } }))
                        }
                        style={{ width: 68, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right">
                      <input
                        type="number"
                        min="0"
                        value={d.safetyStock}
                        onChange={(e) =>
                          setDrafts((prev) => ({ ...prev, [r.sku]: { ...d, safetyStock: e.target.value } }))
                        }
                        style={{ width: 68, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right">
                      <input
                        type="number"
                        min="1"
                        value={d.leadTimeDays}
                        onChange={(e) =>
                          setDrafts((prev) => ({ ...prev, [r.sku]: { ...d, leadTimeDays: e.target.value } }))
                        }
                        style={{ width: 60, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right">
                      <button
                        type="button"
                        className="btn xs ghost"
                        onClick={() => setHistorySku(r.sku)}
                      >
                        Diff
                      </button>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </Modal>

      <VersionHistoryDrawer
        open={Boolean(historySku)}
        onClose={() => setHistorySku(null)}
        entityType="ReorderRule"
        entityId={historySku}
        title={`Lịch sử quy tắc ROP · ${historySku || ''}`}
        flash={flash}
      />
    </>
  );
}

export function ReplenishmentPlannerPage({ setSubbarActions, onOpenPart, flash }) {
  const navigate = useNavigate();
  const [items, setItems] = useState([]);
  const [summary, setSummary] = useState({ count: 0, criticalCount: 0, highCount: 0, totalSuggestedQty: 0, totalEstimatedCost: 0 });
  const [warehouses, setWarehouses] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [q, setQ] = useState('');
  const [whFilter, setWhFilter] = useState('');
  const [supFilter, setSupFilter] = useState('');
  const [abcFilter, setAbcFilter] = useState('');
  const [belowRopOnly, setBelowRopOnly] = useState(true);
  const [selectedSkus, setSelectedSkus] = useState([]);
  const [qtyOverrides, setQtyOverrides] = useState({});
  const [rulesModalOpen, setRulesModalOpen] = useState(false);
  const [busy, setBusy] = useState(false);

  async function load() {
    try {
      const qs = new URLSearchParams();
      if (whFilter) qs.set('warehouseCode', whFilter);
      if (supFilter) qs.set('supplierCode', supFilter);
      if (abcFilter) qs.set('abcClass', abcFilter);
      if (q.trim()) qs.set('q', q.trim());
      qs.set('belowRopOnly', String(belowRopOnly));

      const [sugRes, whRes, supRes] = await Promise.all([
        api(`/api/v1/replenishment/suggestions?${qs.toString()}`),
        api('/api/v1/master/warehouses'),
        api('/api/v1/master/suppliers'),
      ]);
      const list = sugRes?.items || [];
      setItems(list);
      setSummary({
        count: sugRes?.count || 0,
        criticalCount: sugRes?.criticalCount || 0,
        highCount: sugRes?.highCount || 0,
        totalSuggestedQty: sugRes?.totalSuggestedQty || 0,
        totalEstimatedCost: sugRes?.totalEstimatedCost || 0,
      });
      setWarehouses(whRes?.items || []);
      setSuppliers(supRes?.items || []);

      const nextOverrides = {};
      list.forEach((x) => {
        nextOverrides[x.sku] = x.suggestedOrderQty > 0 ? x.suggestedOrderQty : Math.max(10, x.maxStock - x.netPosition);
      });
      setQtyOverrides(nextOverrides);
      setSelectedSkus((prev) => prev.filter((s) => list.some((x) => x.sku === s)));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [whFilter, supFilter, abcFilter, belowRopOnly]);

  async function recalcAbcXyz() {
    setBusy(true);
    try {
      const res = await api('/api/v1/replenishment/recalculate', { method: 'POST' });
      flash(true, `Đã tính lại ABC-XYZ, ADU và tồn an toàn cho ${res.updatedSkus} mã phụ tùng.`);
      await load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  async function generateBatchDraftPo(targetSkus = null) {
    const skus = targetSkus && targetSkus.length > 0 ? targetSkus : items.filter((x) => x.needsReorder).map((x) => x.sku);
    if (skus.length === 0) {
      flash(false, 'Chưa có phụ tùng nào được chọn để lập Đơn mua hàng nháp (Draft PO).');
      return;
    }
    setBusy(true);
    try {
      const overrides = skus.map((sku) => ({
        sku,
        qty: Math.max(1, Number(qtyOverrides[sku] || 10)),
      }));
      const res = await api('/api/v1/replenishment/generate-po', {
        method: 'POST',
        body: {
          skus,
          warehouseCode: whFilter || 'KHO-PT01',
          overrides,
          note: 'Lập hàng loạt Draft PO từ Bảng hoạch định tái đặt hàng',
        },
      });
      const poNos = (res?.orders || []).map((o) => o.PoNo || o.poNo).filter(Boolean).join(', ');
      flash(true, `Đã tạo ${res.createdCount} Đơn mua hàng nháp (${poNos}).`);
      setSelectedSkus([]);
      await load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Hoach dinh Tai dat hang ROP',
              ['SKU', 'Tên phụ tùng', 'NCC ưu tiên', 'ABC-XYZ', 'Khả dụng', 'Đang về', 'Min', 'ROP', 'Max', 'Gợi ý đặt', 'Dự toán vốn'],
              items.map((a) => [
                a.sku,
                a.name,
                a.preferredSupplierCode || '',
                `${a.abcClass}${a.xyzClass || ''}`,
                a.availableQty,
                a.onOrderQty,
                a.minStock,
                a.reorderPoint,
                a.maxStock,
                qtyOverrides[a.sku] ?? a.suggestedOrderQty,
                (qtyOverrides[a.sku] ?? a.suggestedOrderQty) * a.costPrice,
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
              'KE HOACH TAI DAT HANG THEO DINH MUC ROP',
              ['SKU', 'Tên phụ tùng', 'NCC', 'Khả dụng/Đang về', 'Min/ROP/Max', 'Đặt bổ sung', 'Dự toán'],
              items.map((a) => [
                a.sku,
                a.name,
                a.preferredSupplierCode || '',
                `${a.availableQty} / +${a.onOrderQty}`,
                `${a.minStock}/${a.reorderPoint}/${a.maxStock}`,
                `+${qtyOverrides[a.sku] ?? a.suggestedOrderQty}`,
                fmtMoney((qtyOverrides[a.sku] ?? a.suggestedOrderQty) * a.costPrice),
              ])
            )
          }
        >
          In / Tải PDF
        </button>
        <button type="button" className="btn ghost sm" onClick={() => setRulesModalOpen(true)}>
          Quy tắc tái đặt (ROP)
        </button>
        <button type="button" className="btn ghost sm" disabled={busy} onClick={recalcAbcXyz}>
          Tính lại ABC-XYZ &amp; ROP
        </button>
        <button
          type="button"
          className="btn sm"
          disabled={busy || items.length === 0}
          onClick={() => generateBatchDraftPo(selectedSkus)}
        >
          {busy ? 'Đang tạo Draft PO...' : selectedSkus.length > 0 ? `Tạo Draft PO (${selectedSkus.length} mã)` : '⚡ Tạo Draft PO theo NCC'}
        </button>
      </>
    );
  }, [items, selectedSkus, qtyOverrides, busy]);

  const pag = usePagination(items, 15);
  const allItemSkus = useMemo(() => items.map((x) => x.sku), [items]);

  function toggleSelect(sku) {
    setSelectedSkus((prev) => (prev.includes(sku) ? prev.filter((s) => s !== sku) : [...prev, sku]));
  }

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Mã phụ tùng cần tái đặt</span>
          </div>
          <div className="kpi-val">{summary.count}</div>
          <div className="kpi-sub">Khẩn cấp: {summary.criticalCount} · Ưu tiên cao: {summary.highCount}</div>
        </div>
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Tổng SL gợi ý nhập</span>
          </div>
          <div className="kpi-val">{summary.totalSuggestedQty.toLocaleString('vi-VN')}</div>
          <div className="kpi-sub">Bù về định mức MaxStock</div>
        </div>
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Dự toán ngân sách PO</span>
          </div>
          <div className="kpi-val">{fmtMoney(summary.totalEstimatedCost)}</div>
          <div className="kpi-sub">Tính theo giá vốn BQGQ</div>
        </div>
        <div className="kpi" onClick={() => navigate('/operations/purchase-orders')}>
          <div className="kpi-top">
            <span className="kpi-label">Đơn mua hàng (PO)</span>
          </div>
          <div className="kpi-val">Quản lý PO →</div>
          <div className="kpi-sub">Xem danh sách đơn nháp &amp; duyệt</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm SKU / Tên phụ tùng / NCC</label>
          <input
            value={q}
            onChange={(e) => setQ(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && load()}
            placeholder="VD: PT-BRAKE, NCC-MOBIS..."
          />
        </div>
        <div className="f-item" style={{ maxWidth: 170 }}>
          <label>Kho</label>
          <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
            <option value="">Tất cả kho</option>
            {warehouses.map((w) => (
              <option key={w.code} value={w.code}>
                {w.code}
              </option>
            ))}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 185 }}>
          <label>Nhà cung cấp ưu tiên</label>
          <select value={supFilter} onChange={(e) => setSupFilter(e.target.value)}>
            <option value="">Tất cả NCC</option>
            {suppliers.map((s) => (
              <option key={s.code} value={s.code}>
                {s.code}
              </option>
            ))}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 130 }}>
          <label>Nhóm ABC</label>
          <select value={abcFilter} onChange={(e) => setAbcFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="A">Nhóm A</option>
            <option value="B">Nhóm B</option>
            <option value="C">Nhóm C</option>
          </select>
        </div>
        <label className="row" style={{ marginBottom: 6, cursor: 'pointer' }}>
          <input type="checkbox" checked={belowRopOnly} onChange={(e) => setBelowRopOnly(e.target.checked)} />
          <span>Chỉ hiện dưới ROP</span>
        </label>
        <button type="button" className="btn sm" onClick={load}>
          Lọc kế hoạch
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th style={{ width: 34 }}>
                  <input
                    type="checkbox"
                    aria-label="Chọn tất cả"
                    checked={items.length > 0 && selectedSkus.length === items.length}
                    onChange={(e) => setSelectedSkus(e.target.checked ? allItemSkus : [])}
                  />
                </th>
                <th>Mã SKU / OEM</th>
                <th>Tên phụ tùng &amp; Kho</th>
                <th>NCC ưu tiên</th>
                <th>ABC-XYZ</th>
                <th className="right">Khả dụng / Đang về</th>
                <th className="right">Min / ROP / Max</th>
                <th>Mức độ</th>
                <th className="right">SL đặt nháp</th>
                <th className="right">Dự toán vốn</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((a) => {
                const [urgLabel, urgCls] = URGENCY_MAP[a.urgency] || ['Bình thường', 'secondary'];
                const orderQty = Number(qtyOverrides[a.sku] ?? a.suggestedOrderQty ?? 0);
                return (
                  <tr key={a.sku} {...rd(a, () => onOpenPart && onOpenPart(a.sku))}>
                    <td onClick={(e) => e.stopPropagation()}>
                      <input
                        type="checkbox"
                        checked={selectedSkus.includes(a.sku)}
                        onChange={() => toggleSelect(a.sku)}
                        aria-label={`Chọn ${a.sku}`}
                      />
                    </td>
                    <td className="mono">
                      <b>{a.sku}</b>
                      <div className="muted">{a.oemCode || '—'}</div>
                    </td>
                    <td>
                      <b>{a.name}</b>
                      <div className="muted mono">
                        {a.warehouseCode} · {a.locationBin || '—'} · ADU: {a.aduQty}/ngày
                      </div>
                    </td>
                    <td>
                      <span className="mono"><b>{a.preferredSupplierCode}</b></span>
                      <div className="muted">Lead {a.supplierLeadTimeDays} ngày</div>
                    </td>
                    <td>
                      <span className="badge primary">
                        {a.abcClass}
                        {a.xyzClass || ''}
                      </span>
                    </td>
                    <td className="right tnum">
                      <b>{a.availableQty}</b> / <span className="badge info">+{a.onOrderQty}</span>
                    </td>
                    <td className="right tnum">
                      {a.minStock} / <b>{a.reorderPoint}</b> / {a.maxStock}
                    </td>
                    <td>
                      <span className={`badge ${urgCls}`}>{urgLabel}</span>
                    </td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <input
                        type="number"
                        min="1"
                        value={orderQty}
                        onChange={(e) =>
                          setQtyOverrides((prev) => ({
                            ...prev,
                            [a.sku]: Math.max(1, Number(e.target.value || 1)),
                          }))
                        }
                        style={{ width: 74, textAlign: 'right' }}
                      />
                    </td>
                    <td className="right tnum">{fmtMoney(orderQty * a.costPrice)}</td>
                  </tr>
                );
              })}
              {pag.paged.length === 0 && (
                <tr>
                  <td colSpan={10} className="muted">
                    Tất cả phụ tùng đều đang ở mức tồn kho an toàn.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      <VinaFloatingBulkBar
        selectedCount={selectedSkus.length}
        totalCount={items.length}
        unitLabel="mã phụ tùng tái đặt"
        onSelectAll={() => setSelectedSkus(allItemSkus)}
        onClearSelection={() => setSelectedSkus([])}
        actions={[
          {
            key: 'gen-po',
            label: 'Sinh hàng loạt Draft PO theo NCC',
            variant: 'primary',
            loading: busy,
            onClick: () => generateBatchDraftPo(selectedSkus),
          },
        ]}
      />

      <ReorderRulesModal
        open={rulesModalOpen}
        onClose={() => setRulesModalOpen(false)}
        onSaved={load}
        flash={flash}
      />
    </>
  );
}

export default ReplenishmentPlannerPage;
