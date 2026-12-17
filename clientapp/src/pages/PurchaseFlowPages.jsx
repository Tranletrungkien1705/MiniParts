import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';

const VI_STATUS = {
  Draft: ['Bản nháp', 'secondary'],
  Approved: ['Đã duyệt', 'info'],
  Ordered: ['Đã đặt nhà cung cấp', 'primary'],
  PartiallyReceived: ['Đã nhận một phần', 'warning'],
  Received: ['Đã nhập đủ', 'success'],
  Cancelled: ['Đã hủy', 'danger'],
  ConvertedToPo: ['Đã chuyển sang đơn mua hàng', 'success'],
};

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== 1. TÁI ĐẶT HÀNG TỒN TỐI THIỂU / TỐI ĐA & ĐIỂM ĐẶT HÀNG LẠI =====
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
      flash(true, `Đã tự động sinh ${res.createdCount} đơn mua hàng nhà cung cấp từ cảnh báo tồn tối thiểu / tối đa.`);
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
      flash(true, `Đã lập ${res.createdCount} đề xuất mua hàng chờ duyệt.`);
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
      flash(true, `Đã tính lại phân loại ABC-XYZ, tiêu thụ bình quân ngày và tồn kho an toàn cho ${res.updatedSkus} mã phụ tùng.`);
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

  const filtered = useMemo(
    () =>
      items.filter(
        (a) => !q.trim() || `${a.sku} ${a.name} ${a.preferredSupplierCode || ''}`.toLowerCase().includes(q.trim().toLowerCase())
      ),
    [items, q]
  );

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Canh bao tai dat hang va Diem dat hang lai',
              ['Mã phụ tùng', 'Tên phụ tùng', 'Nhà cung cấp ưu tiên', 'Tồn kho', 'Khả dụng', 'Đang về', 'Tồn tối thiểu', 'Điểm đặt hàng lại', 'Tồn tối đa', 'Gợi ý đặt', 'Dự toán vốn'],
              filtered.map((a) => [a.sku, a.name, a.preferredSupplierCode || '', a.stockQty, a.availableQty, a.onOrderQty, a.minStock, a.reorderPoint, a.maxStock, a.suggestedOrderQty, a.estimatedCost])
            )
          }
        >
          Xuất Excel cảnh báo đặt hàng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'CANH BAO TAI DAT HANG & DIEM DAT HANG LAI',
              ['Mã phụ tùng', 'Tên phụ tùng', 'Nhà cung cấp', 'Khả dụng', 'Đang về', 'Tối thiểu / Đặt lại', 'Gợi ý đặt', 'Dự toán'],
              filtered.map((a) => [a.sku, a.name, a.preferredSupplierCode || '', a.availableQty, a.onOrderQty, `${a.minStock}/${a.reorderPoint}`, `+${a.suggestedOrderQty}`, fmtMoney(a.estimatedCost)])
            )
          }
        >
          In PDF cảnh báo đặt hàng
        </button>
        <button type="button" className="btn ghost sm" disabled={busy} onClick={recalcAbcXyz}>
          Tính lại phân loại ABC-XYZ &amp; Điểm đặt hàng lại
        </button>
        <button type="button" className="btn info sm" disabled={busy || items.length === 0} onClick={autoCreatePr}>
          + Tạo đề xuất mua hàng
        </button>
        <button type="button" className="btn sm" disabled={busy || items.length === 0} onClick={autoCreatePo}>
          {busy ? 'Đang tạo đơn mua...' : '⚡ Tạo đơn mua tự động theo NCC'}
        </button>
      </>
    );
  }, [filtered, items.length, busy]);

  const pag = usePagination(filtered, 15);

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm mã phụ tùng / Tên phụ tùng / Nhà cung cấp</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: PT-BRAKE, NCC-MOBIS..." />
        </div>
        <button type="button" className="btn ghost sm" onClick={() => navigate('/operations/purchase-orders')}>
          Xem danh sách đơn mua hàng →
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã phụ tùng / Mã hãng</th>
                <th>Tên phụ tùng</th>
                <th>Nhà cung cấp ưu tiên</th>
                <th className="right">Khả dụng / Tồn</th>
                <th className="right">Đang về</th>
                <th className="right">Tối thiểu / Đặt lại / Tối đa</th>
                <th className="right">Đề xuất đặt</th>
                <th className="right">Dự toán giá vốn</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((a) => (
                <tr key={a.sku} {...rd(a, () => onOpenPart(a.sku))}>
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
                    Tất cả phụ tùng đều đạt mức tồn kho an toàn.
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

// ===== 2. ĐƠN MUA HÀNG NHÀ CUNG CẤP & ĐỀ XUẤT MUA HÀNG =====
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
    if (tab === 'pr') {
      setSubbarActions(
        <>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'xlsx',
                'De xuat mua hang',
                ['Số đề xuất', 'Nhà cung cấp', 'Kho nhận', 'Người đề xuất', 'Dự toán vốn (đ)', 'Đơn mua đã chuyển', 'Trạng thái'],
                prs.map((pr) => [pr.prNo, pr.supplierCode, pr.warehouseCode, pr.requestedBy, pr.totalEstimatedCost, pr.convertedPoNo || '', viStatusLabel(pr.status)])
              )
            }
          >
            Xuất Excel đề xuất mua hàng
          </button>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() =>
              exportCurrentTable(
                'pdf',
                'DANH SACH DE XUAT MUA HANG',
                ['Số đề xuất', 'Nhà cung cấp', 'Kho', 'Người đề xuất', 'Dự toán vốn', 'Trạng thái'],
                prs.map((pr) => [pr.prNo, pr.supplierCode, pr.warehouseCode, pr.requestedBy, fmtMoney(pr.totalEstimatedCost), viStatusLabel(pr.status)])
              )
            }
          >
            In PDF đề xuất mua hàng
          </button>
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
            + Tạo đơn mua hàng
          </button>
        </>
      );
      return;
    }

    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Don mua hang Nha cung cap',
              ['Số đơn mua', 'Nhà cung cấp', 'Kho nhận', 'Trạng thái', 'Đã nhận / Đặt', 'Tổng giá trị (đ)', 'Ngày tạo'],
              items.map((p) => [p.poNo, `${p.supplierCode} - ${p.supplierName}`, p.warehouseCode, viStatusLabel(p.status), `${p.receivedQty}/${p.orderedQty}`, p.grandTotal, fmtDT(p.createdAt)])
            )
          }
        >
          Xuất Excel đơn mua hàng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH SACH DON MUA HANG NHA CUNG CAP',
              ['Số đơn mua', 'Nhà cung cấp', 'Kho', 'Trạng thái', 'SL nhận / đặt', 'Tổng tiền'],
              items.map((p) => [p.poNo, p.supplierCode, p.warehouseCode, viStatusLabel(p.status), `${p.receivedQty}/${p.orderedQty}`, fmtMoney(p.grandTotal)])
            )
          }
        >
          In PDF đơn mua hàng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={async () => {
            try {
              const r = await api('/api/v1/purchase-orders/auto-reorder', { method: 'POST' });
              flash(true, `Đã tạo ${r.createdCount} đơn mua hàng tự động từ định mức tồn tối thiểu / tối đa.`);
              load();
            } catch (e) {
              if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
            }
          }}
        >
          ⚡ Tự động đặt hàng theo định mức
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo đơn mua hàng
        </button>
      </>
    );
  }, [items, prs, tab]);

  const pag = usePagination(items, 15);
  const prPag = usePagination(prs, 15);

  async function approvePr(prNo) {
    try {
      await api(`/api/v1/purchase-reqs/${encodeURIComponent(prNo)}/approve`, { method: 'POST' });
      flash(true, `Đã duyệt đề xuất mua hàng ${prNo}.`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function convertPr(prNo) {
    try {
      const r = await api(`/api/v1/purchase-reqs/${encodeURIComponent(prNo)}/convert-to-po`, { method: 'POST' });
      flash(true, `Đã chuyển ${prNo} thành đơn mua hàng ${r.poNo}.`);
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
      flash(false, 'Nhập ít nhất 1 dòng số lượng thực nhận lớn hơn 0.');
      return;
    }
    try {
      const res = await api(`/api/v1/purchase-orders/${encodeURIComponent(selected.poNo)}/receive`, {
        method: 'POST',
        body: { lines, note: 'Nhập kho và cập nhật giá vốn bình quân gia quyền' },
      });
      flash(true, `Đã nhập ${res.receivedNow} đơn vị cho ${selected.poNo} (${viStatusLabel(res.status)}) và cập nhật giá vốn bình quân!`);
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
      flash(true, 'Đã tạo đơn mua hàng nhà cung cấp mới ở trạng thái bản nháp.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'po' ? '' : 'ghost'}`} onClick={() => setTab('po')}>
          Đơn mua hàng nhà cung cấp ({items.length})
        </button>
        <button type="button" className={`btn sm ${tab === 'pr' ? '' : 'ghost'}`} onClick={() => setTab('pr')}>
          Đề xuất mua hàng ({prs.length})
        </button>
      </div>

      {tab === 'pr' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Số đề xuất</th>
                  <th>Nhà cung cấp / Kho</th>
                  <th>Người đề xuất</th>
                  <th className="right">Dự toán vốn</th>
                  <th>Đơn mua đã chuyển</th>
                  <th>Trạng thái</th>
                  <th className="right">Xử lý</th>
                </tr>
              </thead>
              <tbody>
                {prPag.paged.map((pr) => (
                  <tr key={pr.id} {...rd(pr)}>
                    <td className="mono"><b>{pr.prNo}</b></td>
                    <td className="mono">{pr.supplierCode} → {pr.warehouseCode}</td>
                    <td>{pr.requestedBy}</td>
                    <td className="right tnum"><b>{fmtMoney(pr.totalEstimatedCost)}</b></td>
                    <td className="mono">{pr.convertedPoNo || '—'}</td>
                    <td><ViStatusBadge status={pr.status} /></td>
                    <td className="right">
                      {pr.status === 'Draft' && <button type="button" className="btn xs info" onClick={() => approvePr(pr.prNo)}>Duyệt đề xuất</button>}
                      {pr.status === 'Approved' && <button type="button" className="btn xs success" onClick={() => convertPr(pr.prNo)}>Chuyển thành đơn mua</button>}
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
              <label>Trạng thái đơn mua hàng</label>
              <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
                <option value="">Tất cả trạng thái</option>
                <option value="Draft">Bản nháp</option>
                <option value="Approved">Đã duyệt</option>
                <option value="Ordered">Đã đặt nhà cung cấp</option>
                <option value="PartiallyReceived">Đã nhận một phần</option>
                <option value="Received">Đã nhập đủ</option>
                <option value="Cancelled">Đã hủy</option>
              </select>
            </div>
            <div className="muted">
              Quy trình chuẩn: <b>Bản nháp → Đã duyệt → Đã đặt nhà cung cấp → Đã nhận một phần → Đã nhập đủ</b> (tự động tính giá vốn bình quân gia quyền khi nhập hàng).
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Số đơn mua</th>
                    <th>Nhà cung cấp</th>
                    <th>Kho nhận</th>
                    <th>Nguồn tạo</th>
                    <th className="right">Nhận / Đặt</th>
                    <th className="right">Tổng tiền (gồm GTGT)</th>
                    <th>Ngày tạo</th>
                    <th>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {pag.paged.map((po) => (
                    <tr key={po.id} {...rd(po, () => openDetail(po.poNo))}>
                      <td className="mono">
                        <b>{po.poNo}</b>
                      </td>
                      <td>
                        <b>{po.supplierCode}</b>
                        <div className="muted">{po.supplierName}</div>
                      </td>
                      <td className="mono">{po.warehouseCode}</td>
                      <td>{po.isAutoReorder ? <span className="badge primary">Tự động theo định mức</span> : <span className="badge secondary">Tạo thủ công</span>}</td>
                      <td className="right tnum">
                        <b>{po.receivedQty}</b> / {po.orderedQty}
                      </td>
                      <td className="right tnum">
                        <b>{fmtMoney(po.grandTotal)}</b>
                      </td>
                      <td className="mono">{fmtDT(po.createdAt)}</td>
                      <td>
                        <ViStatusBadge status={po.status} />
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
                  <button type="button" className="btn info sm" onClick={() => transition(selected.poNo, 'approve', 'Đã duyệt đơn mua hàng.')}>
                    1. Duyệt đơn mua
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => transition(selected.poNo, 'cancel', 'Đã hủy đơn mua hàng.')}>
                    Hủy đơn mua
                  </button>
                </>
              )}
              {selected.status === 'Approved' && (
                <>
                  <button type="button" className="btn sm" onClick={() => transition(selected.poNo, 'order', 'Đã gửi đơn đặt hàng cho nhà cung cấp.')}>
                    2. Gửi đặt hàng nhà cung cấp
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => transition(selected.poNo, 'cancel', 'Đã hủy đơn mua hàng.')}>
                    Hủy đơn mua
                  </button>
                </>
              )}
              {(selected.status === 'Ordered' || selected.status === 'PartiallyReceived' || selected.status === 'Approved') && (
                <button type="button" className="btn success sm" onClick={receiveGoods}>
                  3. Nhập kho &amp; cập nhật giá vốn bình quân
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
                <ViStatusBadge status={selected.status} />
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Tổng cộng (có thuế GTGT)</span>
              <span className="v tnum">
                <b>{fmtMoney(selected.grandTotal)}</b>
              </span>
            </div>
          </div>

          <div className="section-h">Chi tiết dòng hàng &amp; nhận hàng nhập kho</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng / Tên</th>
                  <th className="right">Đặt mua</th>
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
                    <tr key={l.id} {...rd(l)}>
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
          title="Tạo đơn mua hàng nhà cung cấp"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="poCreateForm" className="btn sm">
                Tạo đơn mua
              </button>
            </>
          }
        >
          <form id="poCreateForm" onSubmit={submitCreatePo}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Nhà cung cấp *</label>
                <select value={newPo.supplierCode || ''} onChange={(e) => setNewPo({ ...newPo, supplierCode: e.target.value })}>
                  <option value="">-- Chọn NCC --</option>
                  {suppliers.map((s) => (
                    <option key={s.code} value={s.code}>
                      {s.code} — {s.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Kho nhận hàng *</label>
                <select value={newPo.warehouseCode || ''} onChange={(e) => setNewPo({ ...newPo, warehouseCode: e.target.value })}>
                  <option value="">-- Chọn kho nhận --</option>
                  {warehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code} — {w.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Ghi chú đơn mua hàng</label>
                <input value={newPo.note} onChange={(e) => setNewPo({ ...newPo, note: e.target.value })} placeholder="VD: Bổ sung định kỳ..." />
              </div>
            </div>
            <div className="section-h">Danh sách phụ tùng đặt mua</div>
            {newPo.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku || ''}
                  onChange={(e) => {
                    const p = parts.find((x) => x.sku === e.target.value);
                    const next = [...newPo.lines];
                    next[idx] = { ...ln, sku: e.target.value, unitCost: p ? p.costPrice : ln.unitCost };
                    setNewPo({ ...newPo, lines: next });
                  }}
                >
                  <option value="">-- Chọn phụ tùng --</option>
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
