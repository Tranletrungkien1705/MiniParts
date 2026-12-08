import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, StatusBadge, usePagination } from '../components/UiComponents';

// ===== 1. TÁI ĐẶT HÀNG MIN/MAX & ROP =====
export function ReorderPage({ setSubbarActions, onOpenPart, flash }) {
  const navigate = useNavigate();
  const [items, setItems] = useState([]);
  const [q, setQ] = useState('');
  const [busy, setBusy] = useState(false);

  async function load() {
    try {
      const res = await api('/api/parts/reorder-alerts');
      setItems(res.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function autoCreatePo() {
    setBusy(true);
    try {
      const res = await api('/api/v1/purchase-orders/auto-reorder', { method: 'POST' });
      flash(true, `Đã tự động sinh ${res.createdCount} đơn mua hàng NCC (PO) từ cảnh báo Min/Max.`);
      navigate('/operations/purchase-orders');
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  async function autoCreatePr() {
    setBusy(true);
    try {
      const res = await api('/api/v1/purchase-reqs/from-rop', { method: 'POST' });
      flash(true, `Đã lập ${res.createdCount} Đề xuất mua hàng (PR) chờ duyệt.`);
      navigate('/operations/purchase-orders');
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  async function recalcAbcXyz() {
    setBusy(true);
    try {
      const res = await api('/api/v1/replenishment/recalculate', { method: 'POST' });
      flash(true, `Đã tính lại ABC-XYZ, ADU & Safety Stock cho ${res.updatedSkus} SKU.`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    } finally {
      setBusy(false);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Canh bao dat hang MinMax',
              ['SKU', 'Tên phụ tùng', 'NCC ưu tiên', 'Tồn', 'Khả dụng', 'Đang về (PO)', 'MinStock', 'ROP', 'MaxStock', 'Gợi ý đặt', 'Dự toán vốn'],
              items.map((a) => [a.sku, a.name, a.preferredSupplierCode || '', a.stockQty, a.availableQty, a.onOrderQty, a.minStock, a.reorderPoint, a.maxStock, a.suggestedOrderQty, a.estimatedCost])
            )
          }
        >
          Xuất Excel bảng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'CANH BAO TAI DAT HANG MIN-MAX & ROP',
              ['SKU', 'Tên phụ tùng', 'NCC', 'Khả dụng', 'Đang về', 'Min/ROP', 'Gợi ý đặt', 'Dự toán'],
              items.map((a) => [a.sku, a.name, a.preferredSupplierCode || '', a.availableQty, a.onOrderQty, `${a.minStock}/${a.reorderPoint}`, `+${a.suggestedOrderQty}`, fmtMoney(a.estimatedCost)])
            )
          }
        >
          In PDF bảng
        </button>
        <button type="button" className="btn ghost sm" disabled={busy} onClick={recalcAbcXyz}>
          Tính lại ABC-XYZ &amp; ROP
        </button>
        <button type="button" className="btn info sm" disabled={busy || items.length === 0} onClick={autoCreatePr}>
          + Tạo Đề xuất mua (PR)
        </button>
        <button type="button" className="btn sm" disabled={busy || items.length === 0} onClick={autoCreatePo}>
          {busy ? 'Đang tạo PO...' : '⚡ Tạo PO tự động theo NCC'}
        </button>
      </>
    );
  }, [items, busy]);

  const filtered = items.filter(
    (a) => !q.trim() || `${a.sku} ${a.name} ${a.preferredSupplierCode || ''}`.toLowerCase().includes(q.trim().toLowerCase())
  );
  const pag = usePagination(filtered, 15);

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm SKU / Tên phụ tùng / NCC</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: PT-BRAKE, NCC-MOBIS..." />
        </div>
        <button type="button" className="btn ghost sm" onClick={() => navigate('/operations/purchase-orders')}>
          Xem danh sách PO NCC →
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>SKU / OEM</th>
                <th>Tên phụ tùng</th>
                <th>NCC ưu tiên</th>
                <th className="right">Khả dụng / Tồn</th>
                <th className="right">Đang về (PO)</th>
                <th className="right">Min / ROP / Max</th>
                <th className="right">Đề xuất đặt</th>
                <th className="right">Dự toán giá vốn</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((a) => (
                <tr key={a.sku} className="clickable" onClick={() => onOpenPart(a.sku)}>
                  <td className="mono">
                    <b>{a.sku}</b>
                    <div className="muted">{a.oemCode || '—'}</div>
                  </td>
                  <td>
                    <b>{a.name}</b>
                    <div className="muted mono">
                      {a.warehouseCode} · {a.locationBin || '—'}
                    </div>
                  </td>
                  <td className="mono">{a.preferredSupplierCode || 'NCC-MOBIS'}</td>
                  <td className="right tnum">
                    <span className="badge danger">
                      {a.availableQty} / {a.stockQty} {a.unit}
                    </span>
                  </td>
                  <td className="right tnum">
                    {a.onOrderQty > 0 ? <span className="badge info">+{a.onOrderQty}</span> : '0'}
                  </td>
                  <td className="right tnum">
                    {a.minStock} / {a.reorderPoint} / {a.maxStock}
                  </td>
                  <td className="right tnum">
                    <b style={{ color: 'var(--brand)' }}>
                      +{a.suggestedOrderQty} {a.unit}
                    </b>
                  </td>
                  <td className="right tnum">{fmtMoney(a.estimatedCost)}</td>
                </tr>
              ))}
              {pag.paged.length === 0 && (
                <tr>
                  <td colSpan={8} className="muted">
                    Tất cả phụ tùng đều đạt mức tồn an toàn.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== 2. ĐƠN MUA HÀNG NCC (PO STATE MACHINE) =====
export function PurchaseOrdersPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [parts, setParts] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [selected, setSelected] = useState(null);
  const [receiveInputs, setReceiveInputs] = useState({});
  const [createOpen, setCreateOpen] = useState(false);
  const [tab, setTab] = useState('po');
  const [prs, setPrs] = useState([]);
  const [newPo, setNewPo] = useState({ supplierCode: 'NCC-MOBIS', warehouseCode: 'KHO-PT01', note: '', lines: [{ sku: 'PT-BRAKE-PAD', orderedQty: 15, unitCost: 640000 }] });

  async function load() {
    try {
      const [poRes, supRes, whRes, ptRes, prRes] = await Promise.all([
        api(`/api/v1/purchase-orders?status=${encodeURIComponent(statusFilter)}`),
        api('/api/v1/master/suppliers'),
        api('/api/v1/master/warehouses'),
        api('/api/parts?pageSize=200'),
        api('/api/v1/purchase-reqs'),
      ]);
      setItems(poRes.items || []);
      setSuppliers(supRes.items || []);
      setWarehouses(whRes.items || []);
      setParts(ptRes.items || []);
      setPrs(prRes.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [statusFilter]);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Don mua hang NCC',
              ['Số PO', 'Nhà cung cấp', 'Kho nhận', 'Trạng thái', 'Đã nhận / Đặt', 'Tổng giá trị', 'Ngày tạo'],
              items.map((p) => [p.poNo, `${p.supplierCode} - ${p.supplierName}`, p.warehouseCode, p.status, `${p.receivedQty}/${p.orderedQty}`, p.grandTotal, fmtDT(p.createdAt)])
            )
          }
        >
          Xuất Excel bảng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH SACH DON MUA HANG NCC (PO)',
              ['Số PO', 'NCC', 'Kho', 'Trạng thái', 'SL Nhận/Đặt', 'Tổng tiền'],
              items.map((p) => [p.poNo, p.supplierCode, p.warehouseCode, p.status, `${p.receivedQty}/${p.orderedQty}`, fmtMoney(p.grandTotal)])
            )
          }
        >
          In PDF bảng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={async () => {
            try {
              const r = await api('/api/v1/purchase-orders/auto-reorder', { method: 'POST' });
              flash(true, `Đã tạo ${r.createdCount} PO tự động từ định mức Min/Max.`);
              load();
            } catch (e) {
              if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
            }
          }}
        >
          ⚡ Auto-Reorder Min/Max
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo Đơn mua NCC
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);
  const prPag = usePagination(prs, 15);

  async function approvePr(prNo) {
    try {
      await api(`/api/v1/purchase-reqs/${encodeURIComponent(prNo)}/approve`, { method: 'POST' });
      flash(true, `Đã duyệt đề xuất mua ${prNo}.`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function convertPr(prNo) {
    try {
      const r = await api(`/api/v1/purchase-reqs/${encodeURIComponent(prNo)}/convert-to-po`, { method: 'POST' });
      flash(true, `Đã chuyển ${prNo} thành Đơn mua NCC ${r.poNo}.`);
      setTab('po');
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function openDetail(poNo) {
    try {
      const d = await api(`/api/v1/purchase-orders/${encodeURIComponent(poNo)}`);
      setSelected(d);
      const initRec = {};
      (d.lines || []).forEach((l) => {
        initRec[l.sku] = Math.max(0, l.orderedQty - l.ReceivedQty || l.orderedQty - l.receivedQty);
      });
      setReceiveInputs(initRec);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function transition(poNo, action, msg) {
    try {
      await api(`/api/v1/purchase-orders/${encodeURIComponent(poNo)}/${action}`, { method: 'POST' });
      flash(true, msg);
      await openDetail(poNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function receiveGoods() {
    if (!selected) return;
    const lines = (selected.lines || [])
      .map((l) => ({ sku: l.sku, receiveQty: Number(receiveInputs[l.sku] ?? 0) }))
      .filter((x) => x.receiveQty > 0);
    if (lines.length === 0) {
      flash(false, 'Nhập ít nhất 1 dòng số lượng thực nhận > 0.');
      return;
    }
    try {
      const res = await api(`/api/v1/purchase-orders/${encodeURIComponent(selected.poNo)}/receive`, {
        method: 'POST',
        body: { lines, note: 'Nhập kho & cập nhật giá vốn BQGQ' },
      });
      flash(true, `Đã nhập ${res.receivedNow} đv cho ${selected.poNo} (${res.status}) và cập nhật giá vốn bình quân!`);
      await openDetail(selected.poNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitCreatePo(e) {
    e.preventDefault();
    try {
      await api('/api/v1/purchase-orders', {
        method: 'POST',
        body: {
          supplierCode: newPo.supplierCode,
          warehouseCode: newPo.warehouseCode,
          note: newPo.note,
          lines: newPo.lines.map((l) => ({ sku: l.sku, orderedQty: Number(l.orderedQty), unitCost: Number(l.unitCost) })),
        },
      });
      setCreateOpen(false);
      flash(true, 'Đã tạo Đơn mua hàng NCC mới (Draft).');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'po' ? '' : 'ghost'}`} onClick={() => setTab('po')}>Đơn mua NCC — PO ({items.length})</button>
        <button type="button" className={`btn sm ${tab === 'pr' ? '' : 'ghost'}`} onClick={() => setTab('pr')}>Đề xuất mua hàng — PR ({prs.length})</button>
      </div>

      {tab === 'pr' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Số PR</th><th>NCC / Kho</th><th>Người đề xuất</th><th className="right">Dự toán vốn</th><th>PO đã chuyển</th><th>Trạng thái</th><th className="right">Xử lý</th></tr>
              </thead>
              <tbody>
                {prPag.paged.map((pr) => (
                  <tr key={pr.id}>
                    <td className="mono"><b>{pr.prNo}</b></td>
                    <td className="mono">{pr.supplierCode} → {pr.warehouseCode}</td>
                    <td>{pr.requestedBy}</td>
                    <td className="right tnum"><b>{fmtMoney(pr.totalEstimatedCost)}</b></td>
                    <td className="mono">{pr.convertedPoNo || '—'}</td>
                    <td><StatusBadge status={pr.status} /></td>
                    <td className="right">
                      {pr.status === 'Draft' && <button type="button" className="btn xs info" onClick={() => approvePr(pr.prNo)}>Duyệt PR</button>}
                      {pr.status === 'Approved' && <button type="button" className="btn xs success" onClick={() => convertPr(pr.prNo)}>Chuyển thành PO</button>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...prPag} onPageChange={prPag.setPage} onPageSizeChange={prPag.setPageSize} />
        </div>
      ) : (
        <>
          <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 260 }}>
          <label>Trạng thái luồng PO</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả trạng thái</option>
            <option value="Draft">Draft (Nháp)</option>
            <option value="Approved">Approved (Đã duyệt)</option>
            <option value="Ordered">Ordered (Đã đặt NCC)</option>
            <option value="PartiallyReceived">PartiallyReceived (Nhận một phần)</option>
            <option value="Received">Received (Đã nhận đủ)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
          </select>
        </div>
        <div className="muted">
          Luồng chuẩn: <b>Draft → Approved → Ordered → PartiallyReceived → Received</b> (tự động tính giá vốn BQGQ khi nhận hàng).
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số PO</th>
                <th>Nhà cung cấp</th>
                <th>Kho nhận</th>
                <th>Nguồn</th>
                <th className="right">Nhận / Đặt</th>
                <th className="right">Tổng tiền (gồm VAT)</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((po) => (
                <tr key={po.id} className="clickable" onClick={() => openDetail(po.poNo)}>
                  <td className="mono">
                    <b>{po.poNo}</b>
                  </td>
                  <td>
                    <b>{po.supplierCode}</b>
                    <div className="muted">{po.supplierName}</div>
                  </td>
                  <td className="mono">{po.warehouseCode}</td>
                  <td>{po.isAutoReorder ? <span className="badge primary">Auto ROP</span> : <span className="badge secondary">Thủ công</span>}</td>
                  <td className="right tnum">
                    <b>{po.receivedQty}</b> / {po.orderedQty}
                  </td>
                  <td className="right tnum">
                    <b>{fmtMoney(po.grandTotal)}</b>
                  </td>
                  <td className="mono">{fmtDT(po.createdAt)}</td>
                  <td>
                    <StatusBadge status={po.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
      </>
      )}

      {selected && (
        <Drawer
          title={`Đơn mua hàng ${selected.poNo}`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              {selected.status === 'Draft' && (
                <>
                  <button type="button" className="btn info sm" onClick={() => transition(selected.poNo, 'approve', 'Đã duyệt PO.')}>
                    1. Duyệt PO (Approve)
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => transition(selected.poNo, 'cancel', 'Đã hủy PO.')}>
                    Hủy PO
                  </button>
                </>
              )}
              {selected.status === 'Approved' && (
                <>
                  <button type="button" className="btn sm" onClick={() => transition(selected.poNo, 'order', 'Đã gửi đơn đặt hàng cho NCC.')}>
                    2. Đặt hàng NCC (Order)
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => transition(selected.poNo, 'cancel', 'Đã hủy PO.')}>
                    Hủy PO
                  </button>
                </>
              )}
              {(selected.status === 'Ordered' || selected.status === 'PartiallyReceived' || selected.status === 'Approved') && (
                <button type="button" className="btn success sm" onClick={receiveGoods}>
                  3. Nhập kho &amp; Cập nhật giá vốn MAC
                </button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Nhà cung cấp</span>
              <span className="v">
                {selected.supplierCode} · {selected.supplierName}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Kho nhận</span>
              <span className="v mono">{selected.warehouseCode}</span>
            </div>
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <StatusBadge status={selected.status} />
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Tổng cộng (có VAT)</span>
              <span className="v tnum">
                <b>{fmtMoney(selected.grandTotal)}</b>
              </span>
            </div>
          </div>

          <div className="section-h">Chi tiết dòng hàng &amp; Nhập kho (Receive)</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>SKU / Tên</th>
                  <th className="right">Đặt</th>
                  <th className="right">Đã nhận</th>
                  <th className="right">Đơn giá nhập</th>
                  {(selected.status === 'Ordered' || selected.status === 'PartiallyReceived' || selected.status === 'Approved') && (
                    <th className="right">Thực nhận lần này</th>
                  )}
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => {
                  const rem = Math.max(0, l.orderedQty - l.receivedQty);
                  return (
                    <tr key={l.id}>
                      <td>
                        <b className="mono">{l.sku}</b>
                        <div className="muted">{l.partName}</div>
                      </td>
                      <td className="right tnum">{l.orderedQty}</td>
                      <td className="right tnum">
                        <b>{l.receivedQty}</b>
                      </td>
                      <td className="right tnum">{fmtMoney(l.unitCost)}</td>
                      {(selected.status === 'Ordered' || selected.status === 'PartiallyReceived' || selected.status === 'Approved') && (
                        <td className="right">
                          <input
                            type="number"
                            min="0"
                            max={rem}
                            value={receiveInputs[l.sku] ?? rem}
                            onChange={(e) => setReceiveInputs({ ...receiveInputs, [l.sku]: Number(e.target.value) })}
                            style={{ width: 84, textAlign: 'right' }}
                          />
                        </td>
                      )}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tạo Đơn mua hàng Nhà cung cấp (PO)"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="poCreateForm" className="btn sm">
                Tạo PO
              </button>
            </>
          }
        >
          <form id="poCreateForm" onSubmit={submitCreatePo}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Nhà cung cấp *</label>
                <select value={newPo.supplierCode} onChange={(e) => setNewPo({ ...newPo, supplierCode: e.target.value })}>
                  {suppliers.map((s) => (
                    <option key={s.code} value={s.code}>
                      {s.code} — {s.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Kho nhận hàng *</label>
                <select value={newPo.warehouseCode} onChange={(e) => setNewPo({ ...newPo, warehouseCode: e.target.value })}>
                  {warehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code} — {w.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Ghi chú PO</label>
                <input value={newPo.note} onChange={(e) => setNewPo({ ...newPo, note: e.target.value })} placeholder="VD: Bổ sung định kỳ..." />
              </div>
            </div>
            <div className="section-h">Danh sách phụ tùng đặt mua</div>
            {newPo.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku}
                  onChange={(e) => {
                    const p = parts.find((x) => x.sku === e.target.value);
                    const next = [...newPo.lines];
                    next[idx] = { ...ln, sku: e.target.value, unitCost: p ? p.costPrice : ln.unitCost };
                    setNewPo({ ...newPo, lines: next });
                  }}
                >
                  {parts.map((p) => (
                    <option key={p.sku} value={p.sku}>
                      {p.sku} — {p.name} (Tồn: {p.stockQty})
                    </option>
                  ))}
                </select>
                <input
                  type="number"
                  min="1"
                  style={{ width: 90 }}
                  value={ln.orderedQty}
                  onChange={(e) => {
                    const next = [...newPo.lines];
                    next[idx] = { ...ln, orderedQty: e.target.value };
                    setNewPo({ ...newPo, lines: next });
                  }}
                />
                <input
                  type="number"
                  min="0"
                  style={{ width: 120 }}
                  value={ln.unitCost}
                  onChange={(e) => {
                    const next = [...newPo.lines];
                    next[idx] = { ...ln, unitCost: e.target.value };
                    setNewPo({ ...newPo, lines: next });
                  }}
                />
                {newPo.lines.length > 1 && (
                  <button
                    type="button"
                    className="btn xs danger"
                    onClick={() => setNewPo({ ...newPo, lines: newPo.lines.filter((_, i) => i !== idx) })}
                  >
                    Xóa
                  </button>
                )}
              </div>
            ))}
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => {
                const first = parts[0];
                setNewPo({ ...newPo, lines: [...newPo.lines, { sku: first?.sku || 'PT-OIL-5W30', orderedQty: 10, unitCost: first?.costPrice || 100000 }] });
              }}
            >
              + Thêm dòng phụ tùng
            </button>
          </form>
        </Modal>
      )}
    </>
  );
}
