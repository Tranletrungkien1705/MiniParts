import React, { useEffect, useState } from 'react';
import { api, downloadExport, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, StatusBadge, usePagination } from '../components/UiComponents';

// ===== 1. ĐƠN HÀNG ĐẠI LÝ B2B =====
export function B2BOrdersPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [dealers, setDealers] = useState([]);
  const [parts, setParts] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [dealerFilter, setDealerFilter] = useState('');
  const [selected, setSelected] = useState(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [xmlPreview, setXmlPreview] = useState(null);
  const [rmas, setRmas] = useState([]);
  const [tab, setTab] = useState('orders');
  const [form, setForm] = useState({ dealerCode: 'VN001', note: '', lines: [{ sku: 'PT-OIL-5W30', qty: 5 }] });

  async function load() {
    try {
      const qs = new URLSearchParams();
      if (statusFilter) qs.set('status', statusFilter);
      if (dealerFilter) qs.set('dealer', dealerFilter);
      const [ordRes, dlRes, ptRes, rmaRes] = await Promise.all([
        api('/api/orders?' + qs.toString()),
        api('/api/v1/master/dealers'),
        api('/api/parts?pageSize=200'),
        api('/api/v1/sales-returns'),
      ]);
      setItems(ordRes.items || []);
      setDealers(dlRes.items || []);
      setParts(ptRes.items || []);
      setRmas(rmaRes.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [statusFilter, dealerFilter]);

  useEffect(() => {
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Don hang Dai ly B2B',
              ['Số đơn', 'Đại lý', 'Trạng thái', 'Tổng tiền (đ)', 'Ngày tạo', 'Xác nhận', 'Xuất giao'],
              items.map((o) => [o.orderNo, o.dealerCode, o.status, o.total, fmtDT(o.createdAt), fmtDT(o.confirmedAt), fmtDT(o.shippedAt)])
            )
          }
        >
          Xuất Excel đơn hàng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'DANH SACH DON HANG DAI LY B2B',
              ['Số đơn', 'Đại lý', 'Trạng thái', 'Tổng tiền', 'Ngày tạo'],
              items.map((o) => [o.orderNo, o.dealerCode, o.status, fmtMoney(o.total), fmtDT(o.createdAt)])
            )
          }
        >
          In PDF đơn hàng
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo đơn B2B mới
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);
  const rmaPag = usePagination(rmas, 15);

  async function openDetail(orderNo) {
    try {
      const d = await api(`/api/orders/${encodeURIComponent(orderNo)}`);
      setSelected(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function openTt78Xml(orderNo) {
    try {
      const d = await api(`/api/v1/invoices/tt78/order/${encodeURIComponent(orderNo)}/xml`);
      setXmlPreview(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function overrideCredit(orderNo) {
    const reason = window.prompt('Nhập lý do duyệt ngoại lệ công nợ (Credit Override):', 'Khách hàng VIP cam kết thanh toán trong 48h');
    if (!reason) return;
    try {
      await api(`/api/orders/${encodeURIComponent(orderNo)}/override-credit`, { method: 'POST', body: { reason, confirmImmediately: true } });
      flash(true, `Đã duyệt ngoại lệ tín dụng cho ${orderNo}. Bây giờ có thể Xác nhận & Trừ kho.`);
      await openDetail(orderNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createRmaFromOrder(ord) {
    const line = (ord.lines || [])[0];
    if (!line) return;
    const reason = window.prompt(`Tạo phiếu trả hàng (RMA) cho đơn ${ord.orderNo} — Lý do trả:`, 'Đại lý đặt nhầm mã / dư tồn');
    if (!reason) return;
    try {
      const r = await api('/api/v1/sales-returns', {
        method: 'POST',
        body: { orderNo: ord.orderNo, reason, lines: [{ sku: line.sku, qty: 1, condition: 'Good' }] },
      });
      flash(true, `Đã tạo phiếu trả hàng ${r.rmaNo}.`);
      setTab('rma');
      setSelected(null);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function processRma(rmaNo, action) {
    try {
      await api(`/api/v1/sales-returns/${encodeURIComponent(rmaNo)}/${action}`, { method: 'POST' });
      flash(true, action === 'restock' ? `Đã nhập hoàn kho & giảm công nợ cho ${rmaNo}.` : `Đã phát hành giảm trừ công nợ cho ${rmaNo}.`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function act(orderNo, action, msg) {
    try {
      await api(`/api/orders/${encodeURIComponent(orderNo)}/${action}`, { method: 'POST' });
      flash(true, msg);
      setSelected(null);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createOrder(e) {
    e.preventDefault();
    try {
      await api('/api/orders', {
        method: 'POST',
        body: { dealerCode: form.dealerCode, note: form.note || null, lines: form.lines.map((l) => ({ sku: l.sku, qty: Number(l.qty || 1) })) },
      });
      setCreateOpen(false);
      flash(true, 'Đã tạo đơn hàng B2B (Draft).');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'orders' ? '' : 'ghost'}`} onClick={() => setTab('orders')}>Đơn hàng Đại lý B2B ({items.length})</button>
        <button type="button" className={`btn sm ${tab === 'rma' ? '' : 'ghost'}`} onClick={() => setTab('rma')}>Hàng trả lại B2B / RMA ({rmas.length})</button>
      </div>

      {tab === 'rma' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Số RMA</th><th>Đơn gốc</th><th>Đại lý</th><th>Lý do trả hàng</th><th className="right">Giá trị hoàn</th><th>Trạng thái</th><th className="right">Xử lý</th></tr>
              </thead>
              <tbody>
                {rmaPag.paged.map((r) => (
                  <tr key={r.id}>
                    <td className="mono"><b>{r.rmaNo}</b></td>
                    <td className="mono">{r.orderNo}</td>
                    <td className="mono">{r.dealerCode}</td>
                    <td>{r.reason}</td>
                    <td className="right tnum"><b>{fmtMoney(r.totalRefund)}</b></td>
                    <td><StatusBadge status={r.status} /></td>
                    <td className="right">
                      {r.status === 'Requested' && (
                        <button type="button" className="btn xs success" onClick={() => processRma(r.rmaNo, 'restock')}>Nhập hoàn kho &amp; Trừ nợ</button>
                      )}
                      {r.status === 'Restocked' && (
                        <button type="button" className="btn xs info" onClick={() => processRma(r.rmaNo, 'credit')}>Chốt Credit Note</button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...rmaPag} onPageChange={rmaPag.setPage} onPageSizeChange={rmaPag.setPageSize} />
        </div>
      ) : (
        <>
          <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Trạng thái đơn</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="Draft">Draft (Đơn nháp)</option>
            <option value="Confirmed">Confirmed (Đã xác nhận)</option>
            <option value="Shipped">Shipped (Đã xuất giao)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 240 }}>
          <label>Đại lý B2B</label>
          <select value={dealerFilter} onChange={(e) => setDealerFilter(e.target.value)}>
            <option value="">Tất cả đại lý</option>
            {dealers.map((d) => (
              <option key={d.dealerCode} value={d.dealerCode}>
                {d.dealerCode} — {d.name}
              </option>
            ))}
          </select>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số Đơn hàng</th>
                <th>Đại lý đặt</th>
                <th className="right">Tổng tiền</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
                <th className="right">Phiếu in</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((o) => (
                <tr key={o.orderNo} className="clickable" onClick={() => openDetail(o.orderNo)}>
                  <td className="mono">
                    <b>{o.orderNo}</b>
                  </td>
                  <td className="mono">{o.dealerCode}</td>
                  <td className="right tnum">
                    <b>{fmtMoney(o.total)}</b>
                  </td>
                  <td className="mono">{fmtDT(o.createdAt)}</td>
                  <td>
                    <StatusBadge status={o.status} />
                  </td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button
                        type="button"
                        className="btn xs ghost"
                        onClick={() => openTt78Xml(o.orderNo)}
                      >
                        XML TT78
                      </button>
                      <button
                        type="button"
                        className="btn xs ghost"
                        onClick={() =>
                          downloadExport(`/api/v1/export/orders/${encodeURIComponent(o.orderNo)}/slip.pdf`, `phieu-dat-phu-tung-${o.orderNo}.pdf`).catch(
                            (err) => flash(false, err.message)
                          )
                        }
                      >
                        In PDF
                      </button>
                    </div>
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
          title={`Đơn phụ tùng ${selected.orderNo}`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              <button type="button" className="btn ghost sm" onClick={() => openTt78Xml(selected.orderNo)}>
                Xem XML TT78
              </button>
              <button
                type="button"
                className="btn ghost sm"
                onClick={() =>
                  downloadExport(`/api/v1/export/orders/${encodeURIComponent(selected.orderNo)}/slip.pdf`, `phieu-${selected.orderNo}.pdf`).catch(
                    (e) => flash(false, e.message)
                  )
                }
              >
                In phiếu PDF
              </button>
              {selected.status === 'Draft' && (
                <>
                  {!selected.creditOverrideApproved && (
                    <button type="button" className="btn warning sm" onClick={() => overrideCredit(selected.orderNo)}>
                      Duyệt vượt hạn mức nợ
                    </button>
                  )}
                  <button type="button" className="btn sm" onClick={() => act(selected.orderNo, 'confirm', 'Đã xác nhận đơn, kiểm tra tín dụng và trừ tồn kho.')}>
                    Xác nhận &amp; Trừ kho
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.orderNo, 'cancel', 'Đã hủy đơn.')}>
                    Hủy đơn
                  </button>
                </>
              )}
              {selected.status === 'Confirmed' && (
                <>
                  <button type="button" className="btn success sm" onClick={() => act(selected.orderNo, 'ship', 'Đã xuất giao đại lý.')}>
                    Xuất giao đại lý
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.orderNo, 'cancel', 'Đã hủy đơn & hoàn kho.')}>
                    Hủy &amp; Hoàn kho
                  </button>
                </>
              )}
              {selected.status === 'Shipped' && (
                <button type="button" className="btn warning sm" onClick={() => createRmaFromOrder(selected)}>
                  Tạo Trả hàng (RMA)
                </button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Đại lý</span>
              <span className="v mono">{selected.dealerCode}</span>
            </div>
            <div className="dl-item">
              <span className="k">Tổng giá trị</span>
              <span className="v tnum">
                <b>{fmtMoney(selected.total)}</b>
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <StatusBadge status={selected.status} />
              </span>
            </div>
          </div>

          <div className="section-h">Chi tiết dòng hàng ({(selected.lines || []).length})</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>SKU</th>
                  <th>Tên phụ tùng</th>
                  <th className="right">SL</th>
                  <th className="right">Đơn giá</th>
                  <th className="right">Thành tiền</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l, idx) => (
                  <tr key={idx}>
                    <td className="mono">{l.sku}</td>
                    <td>{l.name}</td>
                    <td className="right tnum">{l.qty}</td>
                    <td className="right tnum">{fmtMoney(l.unitPrice)}</td>
                    <td className="right tnum">
                      <b>{fmtMoney(l.lineTotal)}</b>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tạo Đơn đặt phụ tùng Đại lý (B2B)"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="b2bForm" className="btn sm">
                Tạo đơn B2B
              </button>
            </>
          }
        >
          <form id="b2bForm" onSubmit={createOrder}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Đại lý B2B *</label>
                <select value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })}>
                  {dealers.map((d) => (
                    <option key={d.dealerCode} value={d.dealerCode}>
                      {d.dealerCode} — {d.name} ({d.creditStatus})
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Ghi chú đơn</label>
                <input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} placeholder="Giao chành xe / bến xe..." />
              </div>
            </div>
            <div className="section-h">Giỏ hàng phụ tùng (Nhiều dòng)</div>
            {form.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, sku: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                >
                  {parts.map((p) => (
                    <option key={p.sku} value={p.sku}>
                      {p.sku} — {p.name} ({fmtMoney(p.price)} · Khả dụng: {p.availableQty})
                    </option>
                  ))}
                </select>
                <input
                  type="number"
                  min="1"
                  style={{ width: 90 }}
                  value={ln.qty}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, qty: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                />
                {form.lines.length > 1 && (
                  <button
                    type="button"
                    className="btn xs danger"
                    onClick={() => setForm({ ...form, lines: form.lines.filter((_, i) => i !== idx) })}
                  >
                    Xóa
                  </button>
                )}
              </div>
            ))}
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => setForm({ ...form, lines: [...form.lines, { sku: parts[0]?.sku || 'PT-FILTER-OIL', qty: 2 }] })}
            >
              + Thêm dòng phụ tùng
            </button>
          </form>
        </Modal>
      )}

      {xmlPreview && (
        <Modal title={`Hóa đơn điện tử TT78 2.1.0 — ${xmlPreview.docNo}`} onClose={() => setXmlPreview(null)}>
          <div className="row" style={{ marginBottom: 10 }}>
            <span className="badge primary">Mẫu số: {xmlPreview.mauSo}</span>
            <span className="badge success">{xmlPreview.passedAll ? 'Đạt chuẩn TT78' : 'Cảnh báo'}</span>
            <span className="tnum">Tổng thanh toán: <b>{fmtMoney(xmlPreview.grandTotal)}</b></span>
          </div>
          <div style={{ marginBottom: 10, fontSize: 12 }}>
            {(xmlPreview.checks || []).map((c, idx) => (
              <div key={idx}>{c.ok ? '✓' : '✗'} {c.name}</div>
            ))}
          </div>
          <pre style={{ maxHeight: 320, overflow: 'auto', padding: 10, background: '#0f172a', color: '#e2e8f0', borderRadius: 8, fontSize: 11.5 }}>{xmlPreview.xml}</pre>
        </Modal>
      )}
    </>
  );
}

// ===== 2. THẺ KHO & NHẬT KÝ NHẬP XUẤT TỒN =====
export function MovementsPage({ setSubbarActions, onOpenPart, flash }) {
  const [items, setItems] = useState([]);
  const [sku, setSku] = useState('');
  const [typeFilter, setTypeFilter] = useState('');
  const [whFilter, setWhFilter] = useState('');

  async function load() {
    try {
      const qs = new URLSearchParams({ take: '500' });
      if (sku.trim()) qs.set('sku', sku.trim());
      if (typeFilter) qs.set('movementType', typeFilter);
      if (whFilter) qs.set('warehouse', whFilter);
      const res = await api('/api/stock-card?' + qs.toString());
      setItems(res.items || []);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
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
              'The kho Nhap Xuat Ton',
              ['Thời gian', 'SKU', 'Tên phụ tùng', 'Loại GD', 'Số lượng', 'Tồn sau', 'Chứng từ', 'Kho', 'Diễn giải'],
              items.map((m) => [fmtDT(m.at), m.sku, m.partName, m.movementType, m.qty, m.balanceAfter, m.refNo || '', m.warehouseCode, m.note || ''])
            )
          }
        >
          Xuất Excel Thẻ kho
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'SO THE KHO & NHAT KY NHAP XUAT TON',
              ['Thời gian', 'SKU', 'Loại GD', 'SL', 'Tồn sau', 'Chứng từ', 'Kho'],
              items.slice(0, 120).map((m) => [fmtDT(m.at), m.sku, m.movementType, m.qty > 0 ? `+${m.qty}` : `${m.qty}`, m.balanceAfter, m.refNo || '—', m.warehouseCode])
            )
          }
        >
          In PDF Thẻ kho
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Lọc theo mã SKU</label>
          <input value={sku} onChange={(e) => setSku(e.target.value)} placeholder="VD: PT-OIL-5W30..." />
        </div>
        <div className="f-item" style={{ maxWidth: 210 }}>
          <label>Loại giao dịch</label>
          <select value={typeFilter} onChange={(e) => setTypeFilter(e.target.value)}>
            <option value="">Tất cả loại GD</option>
            <option value="IN">IN (Nhập kho)</option>
            <option value="OUT">OUT (Xuất kho)</option>
            <option value="PO_IN">PO_IN (Nhập PO NCC)</option>
            <option value="WORKSHOP_OUT">WORKSHOP_OUT (Xuất Xưởng RO)</option>
            <option value="WORKSHOP_RETURN">WORKSHOP_RETURN (Trả từ RO)</option>
            <option value="TRANSFER_OUT">TRANSFER_OUT (Xuất điều chuyển)</option>
            <option value="TRANSFER_IN">TRANSFER_IN (Nhận điều chuyển)</option>
            <option value="CYCLE_ADJUST">CYCLE_ADJUST (Kiểm kê)</option>
            <option value="ORDER_OUT">ORDER_OUT (Xuất B2B)</option>
            <option value="RMA_IN">RMA_IN (Trả hàng B2B)</option>
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 160 }}>
          <label>Kho</label>
          <input value={whFilter} onChange={(e) => setWhFilter(e.target.value)} placeholder="KHO-PT01" />
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Lọc Thẻ kho
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Thời gian</th>
                <th>SKU</th>
                <th>Tên phụ tùng</th>
                <th>Loại GD</th>
                <th className="right">Số lượng</th>
                <th className="right">Tồn sau</th>
                <th>Chứng từ</th>
                <th>Kho</th>
                <th>Diễn giải</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((m) => (
                <tr key={m.id} className="clickable" onClick={() => onOpenPart(m.sku)}>
                  <td className="mono">{fmtDT(m.at)}</td>
                  <td className="mono">
                    <b>{m.sku}</b>
                  </td>
                  <td>{m.partName}</td>
                  <td>
                    <StatusBadge status={m.movementType} />
                  </td>
                  <td className="right tnum">
                    <b>{m.qty > 0 ? `+${m.qty}` : m.qty}</b>
                  </td>
                  <td className="right tnum">{m.balanceAfter}</td>
                  <td className="mono">{m.refNo || '—'}</td>
                  <td className="mono">{m.warehouseCode}</td>
                  <td>{m.note || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}
