import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, StatusBadge, usePagination } from '../components/UiComponents';

// ===== 1. NHẬP KHO GRN + IQC + PUTAWAY + 3-WAY MATCH =====
export function GrnReceivingPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [pos, setPos] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [selected, setSelected] = useState(null);
  const [iqcInputs, setIqcInputs] = useState({});
  const [createOpen, setCreateOpen] = useState(false);
  const [createPoNo, setCreatePoNo] = useState('');
  const [createInvNo, setCreateInvNo] = useState('');
  const [matchInvNo, setMatchInvNo] = useState('');
  const [matchInvAmt, setMatchInvAmt] = useState(0);

  async function load() {
    try {
      const [gRes, poRes] = await Promise.all([
        api(`/api/v1/grn?status=${encodeURIComponent(statusFilter)}`),
        api('/api/v1/purchase-orders'),
      ]);
      setItems(gRes.items || []);
      const openPos = (poRes.items || []).filter((p) => ['Approved', 'Ordered', 'PartiallyReceived'].includes(p.status));
      setPos(openPos);
      if (openPos.length > 0 && !createPoNo) setCreatePoNo(openPos[0].poNo);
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
              'Phiếu nhập kho GRN IQC',
              ['Số GRN', 'Số PO', 'NCC', 'Kho', 'Giá trị đạt', 'Số HĐ VAT', 'Lệch 3-Way %', 'Đối khớp', 'Trạng thái'],
              items.map((g) => [g.grnNo, g.poNo, g.supplierCode, g.warehouseCode, g.acceptedAmount, g.invoiceNo || '', g.variancePct, g.matchStatus, g.status])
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
              'PHIẾU NHẬP KHO GRN · IQC & ĐỐI KHỚP 3 CHIỀU',
              ['Số GRN', 'Số PO', 'NCC', 'Kho', 'Giá trị đạt', 'Đối khớp', 'Trạng thái'],
              items.map((g) => [g.grnNo, g.poNo, g.supplierCode, g.warehouseCode, fmtMoney(g.acceptedAmount), g.matchStatus, g.status])
            )
          }
        >
          In PDF bảng
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tiếp nhận GRN từ PO
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function openDetail(grnNo) {
    try {
      const d = await api(`/api/v1/grn/${encodeURIComponent(grnNo)}`);
      setSelected(d);
      const init = {};
      (d.lines || []).forEach((l) => {
        init[l.sku] = {
          acceptedQty: l.acceptedQty || l.orderedQty,
          rejectedQty: l.rejectedQty || 0,
          targetBinCode: l.targetBinCode || 'A1-01',
          lotNo: l.lotNo || 'LOT-IQC',
          iqcNote: l.iqcNote || '',
        };
      });
      setIqcInputs(init);
      setMatchInvNo(d.invoiceNo || `HD-${d.supplierCode}`);
      setMatchInvAmt(d.invoiceAmount || d.poAmount || d.acceptedAmount);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitCreate(e) {
    e.preventDefault();
    try {
      const res = await api('/api/v1/grn', { method: 'POST', body: { poNo: createPoNo, invoiceNo: createInvNo || null } });
      setCreateOpen(false);
      flash(true, `Đã lập phiếu tiếp nhận ${res.grnNo} từ PO ${res.poNo}.`);
      load();
      openDetail(res.grnNo);
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function saveIqc() {
    if (!selected) return;
    try {
      const lines = (selected.lines || []).map((l) => ({
        sku: l.sku,
        acceptedQty: Number(iqcInputs[l.sku]?.acceptedQty ?? 0),
        rejectedQty: Number(iqcInputs[l.sku]?.rejectedQty ?? 0),
        targetBinCode: iqcInputs[l.sku]?.targetBinCode || 'A1-01',
        lotNo: iqcInputs[l.sku]?.lotNo || '',
        iqcNote: iqcInputs[l.sku]?.iqcNote || '',
      }));
      await api(`/api/v1/grn/${encodeURIComponent(selected.grnNo)}/iqc`, { method: 'POST', body: { lines } });
      flash(true, `Đã chốt kết quả kiểm định IQC cho ${selected.grnNo}.`);
      await openDetail(selected.grnNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function postPutaway() {
    if (!selected) return;
    try {
      await api(`/api/v1/grn/${encodeURIComponent(selected.grnNo)}/putaway`, { method: 'POST' });
      flash(true, `Đã xếp kệ (Putaway), ghi Lô & cập nhật giá vốn MAC cho ${selected.grnNo}.`);
      await openDetail(selected.grnNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function run3WayMatch() {
    if (!selected) return;
    try {
      const r = await api(`/api/v1/grn/${encodeURIComponent(selected.grnNo)}/three-way-match`, {
        method: 'POST',
        body: { invoiceNo: matchInvNo, invoiceAmount: Number(matchInvAmt || 0) },
      });
      flash(r.matchStatus === 'Matched', `3-Way Match: ${r.matchStatus} (sai lệch ${r.variancePct}%).`);
      await openDetail(selected.grnNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 240 }}>
          <label>Trạng thái GRN / IQC</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="IQC_Inspecting">IQC_Inspecting (Chờ kiểm IQC)</option>
            <option value="PutawayPending">PutawayPending (Chờ xếp kệ)</option>
            <option value="Posted">Posted (Đã nhập sổ)</option>
            <option value="Matched3Way">Matched3Way (Đã đối khớp 3 chiều)</option>
          </select>
        </div>
        <div className="muted">
          Quy trình: <b>Tiếp nhận PO → Kiểm định IQC (Tách hàng lỗi Quarantine Q1-01) → Putaway Bin/Lô &amp; MAC → Đối khớp 3 chiều (PO-GRN-HĐ)</b>.
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số GRN</th>
                <th>Số PO / NCC</th>
                <th>Kho nhận</th>
                <th className="right">Giá trị đạt IQC</th>
                <th>Hóa đơn VAT</th>
                <th>Đối khớp 3 chiều</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((g) => (
                <tr key={g.id} className="clickable" onClick={() => openDetail(g.grnNo)}>
                  <td className="mono"><b>{g.grnNo}</b></td>
                  <td>
                    <b className="mono">{g.poNo}</b>
                    <div className="muted mono">{g.supplierCode}</div>
                  </td>
                  <td className="mono">{g.warehouseCode}</td>
                  <td className="right tnum"><b>{fmtMoney(g.acceptedAmount || g.poAmount)}</b></td>
                  <td>
                    <div className="mono">{g.invoiceNo || '—'}</div>
                    <div className="muted tnum">{fmtMoney(g.invoiceAmount)}</div>
                  </td>
                  <td>
                    <StatusBadge status={g.matchStatus} />
                    <div className="muted tnum">Lệch: {g.variancePct}%</div>
                  </td>
                  <td><StatusBadge status={g.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {selected && (
        <Drawer
          title={`Phiếu nhập & IQC ${selected.grnNo} (PO ${selected.poNo})`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>Đóng</button>
              {selected.status === 'IQC_Inspecting' && (
                <button type="button" className="btn info sm" onClick={saveIqc}>1. Chốt IQC &amp; Phân Bin</button>
              )}
              {(selected.status === 'IQC_Inspecting' || selected.status === 'PutawayPending') && (
                <button type="button" className="btn success sm" onClick={postPutaway}>2. Putaway vào Kệ/Lô &amp; Tính MAC</button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item"><span className="k">PO / NCC</span><span className="v mono">{selected.poNo} · {selected.supplierCode}</span></div>
            <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><StatusBadge status={selected.status} /></span></div>
            <div className="dl-item"><span className="k">Đối khớp 3 chiều</span><span className="v"><StatusBadge status={selected.matchStatus} /> ({selected.variancePct}%)</span></div>
            <div className="dl-item"><span className="k">Giá trị đạt IQC</span><span className="v tnum"><b>{fmtMoney(selected.acceptedAmount)}</b></span></div>
          </div>

          <div className="table-wrap" style={{ marginBottom: 14 }}>
            <table>
              <thead>
                <tr>
                  <th>SKU / Tên</th>
                  <th className="right">SL Đặt</th>
                  <th className="right">Đạt IQC</th>
                  <th className="right">Lỗi (Q1-01)</th>
                  <th>Kệ Putaway / Lô</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => {
                  const editable = selected.status === 'IQC_Inspecting';
                  return (
                    <tr key={l.id}>
                      <td><b className="mono">{l.sku}</b><div className="muted">{l.partName}</div></td>
                      <td className="right tnum">{l.orderedQty}</td>
                      <td className="right">
                        {editable ? (
                          <input type="number" min="0" max={l.orderedQty} style={{ width: 64, textAlign: 'right' }} value={iqcInputs[l.sku]?.acceptedQty ?? l.orderedQty} onChange={(e) => setIqcInputs({ ...iqcInputs, [l.sku]: { ...iqcInputs[l.sku], acceptedQty: Number(e.target.value) } })} />
                        ) : <b>{l.acceptedQty}</b>}
                      </td>
                      <td className="right">
                        {editable ? (
                          <input type="number" min="0" max={l.orderedQty} style={{ width: 64, textAlign: 'right' }} value={iqcInputs[l.sku]?.rejectedQty ?? 0} onChange={(e) => setIqcInputs({ ...iqcInputs, [l.sku]: { ...iqcInputs[l.sku], rejectedQty: Number(e.target.value) } })} />
                        ) : l.rejectedQty}
                      </td>
                      <td>
                        {editable ? (
                          <div className="row">
                            <input style={{ width: 78 }} value={iqcInputs[l.sku]?.targetBinCode || ''} onChange={(e) => setIqcInputs({ ...iqcInputs, [l.sku]: { ...iqcInputs[l.sku], targetBinCode: e.target.value } })} />
                            <input style={{ width: 96 }} value={iqcInputs[l.sku]?.lotNo || ''} onChange={(e) => setIqcInputs({ ...iqcInputs, [l.sku]: { ...iqcInputs[l.sku], lotNo: e.target.value } })} />
                          </div>
                        ) : <span className="mono">{l.targetBinCode} · {l.lotNo}</span>}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          {selected.status === 'Posted' && (
            <div className="card" style={{ background: '#f8fafc', marginBottom: 0 }}>
              <div className="section-h">Đối khớp 3 chiều (PO ↔ GRN ↔ Hóa đơn NCC)</div>
              <div className="form-grid" style={{ marginBottom: 10 }}>
                <div>
                  <label>Số Hóa đơn VAT NCC</label>
                  <input value={matchInvNo} onChange={(e) => setMatchInvNo(e.target.value)} />
                </div>
                <div>
                  <label>Tổng tiền trên Hóa đơn VAT (đ)</label>
                  <input type="number" value={matchInvAmt} onChange={(e) => setMatchInvAmt(e.target.value)} />
                </div>
              </div>
              <button type="button" className="btn sm" onClick={run3WayMatch}>Chạy đối khớp 3 chiều (Ngưỡng ≤ 0.5%)</button>
            </div>
          )}
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tiếp nhận Hàng cổng kho (Tạo GRN từ PO NCC)"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" form="grnForm" className="btn sm">Tạo phiếu GRN</button>
            </>
          }
        >
          <form id="grnForm" onSubmit={submitCreate}>
            <div style={{ marginBottom: 10 }}>
              <label>Chọn Đơn mua NCC (PO đang mở) *</label>
              <select value={createPoNo} onChange={(e) => setCreatePoNo(e.target.value)} required>
                {pos.map((p) => (
                  <option key={p.poNo} value={p.poNo}>{p.poNo} — {p.supplierCode} ({fmtMoney(p.grandTotal)})</option>
                ))}
              </select>
            </div>
            <div>
              <label>Số Hóa đơn / Phiếu giao NCC (tùy chọn)</label>
              <input value={createInvNo} onChange={(e) => setCreateInvNo(e.target.value)} placeholder="VD: HD-NCC-260388" />
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 2. THU HỒI XÁC CŨ & PHỤ TÙNG BẢO HÀNH (CORE RETURN) =====
export function CoreReturnsPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [parts, setParts] = useState([]);
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ reqNo: 'REQ-RO-001', roNo: 'RO26030101', sku: 'PT-BATT-60AH', technicianName: 'Nguyễn Văn Hùng', qty: 1, coreBinCode: 'X1-01', warrantyClaimNo: '', note: '' });

  async function load() {
    try {
      const [cRes, pRes] = await Promise.all([
        api(`/api/v1/core-returns?status=${encodeURIComponent(statusFilter)}`),
        api('/api/parts?pageSize=200'),
      ]);
      setItems(cRes.items || []);
      setParts((pRes.items || []).filter((p) => p.requiresCoreReturn || p.category.includes('Pin') || p.category.includes('Điện')));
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
              'Thu hoi xac cu Core Return',
              ['Số Core', 'Phiếu RO', 'SKU', 'Tên phụ tùng', 'KTV', 'Kệ Core', 'SL', 'Giá trị xác', 'Claim BH', 'Trạng thái'],
              items.map((c) => [c.coreNo, c.roNo, c.sku, c.partName, c.technicianName, c.coreBinCode, c.qty, c.coreValue, c.warrantyClaimNo || '', c.status])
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
              'THEO DOI THU HOI XAC PHU TUNG CU (CORE RETURN)',
              ['Số Core', 'RO', 'SKU', 'KTV', 'Giá trị Core', 'Trạng thái'],
              items.map((c) => [c.coreNo, c.roNo, c.sku, c.technicianName, fmtMoney(c.coreValue), c.status])
            )
          }
        >
          In PDF bảng
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Ghi nhận Phiếu thu Core
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function transition(coreNo, action, label) {
    try {
      await api(`/api/v1/core-returns/${encodeURIComponent(coreNo)}/transition`, { method: 'POST', body: { action } });
      flash(true, `${coreNo}: ${label}`);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitNewCore(e) {
    e.preventDefault();
    try {
      await api('/api/v1/core-returns', { method: 'POST', body: { ...form, qty: Number(form.qty || 1) } });
      setCreateOpen(false);
      flash(true, 'Đã tạo phiếu theo dõi thu hồi xác cũ (Core).');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 250 }}>
          <label>Trạng thái thu hồi xác cũ</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="PendingFromTech">PendingFromTech (Chờ KTV nộp)</option>
            <option value="ReceivedAtCoreBin">ReceivedAtCoreBin (Đã vào kệ Core)</option>
            <option value="InspectedForWarranty">InspectedForWarranty (Đã kiểm định BH)</option>
            <option value="ReturnedToOem">ReturnedToOem (Đã trả hãng OEM)</option>
          </select>
        </div>
        <div className="muted">
          Bắt buộc thu hồi xác cũ đối với ắc quy AGM, Pin LiFePO4, cụm đèn LED trước khi quyết toán đóng RO.
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số Core</th>
                <th>RO / Phiếu lĩnh</th>
                <th>SKU / Tên phụ tùng</th>
                <th>KTV phụ trách</th>
                <th>Kệ Core / Claim BH</th>
                <th className="right">SL / Giá trị xác</th>
                <th>Trạng thái</th>
                <th className="right">Xử lý</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((c) => (
                <tr key={c.id}>
                  <td className="mono"><b>{c.coreNo}</b></td>
                  <td className="mono">
                    <b>{c.roNo}</b>
                    <div className="muted">{c.reqNo}</div>
                  </td>
                  <td>
                    <b className="mono">{c.sku}</b>
                    <div className="muted">{c.partName}</div>
                  </td>
                  <td>{c.technicianName}</td>
                  <td className="mono">
                    {c.coreBinCode}
                    <div className="muted">{c.warrantyClaimNo || '—'}</div>
                  </td>
                  <td className="right tnum">
                    {c.qty} · <b>{fmtMoney(c.coreValue)}</b>
                  </td>
                  <td><StatusBadge status={c.status} /></td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      {c.status === 'PendingFromTech' && (
                        <button type="button" className="btn xs info" onClick={() => transition(c.coreNo, 'receive', 'Đã thu xác cũ vào kệ Core')}>
                          Thu vào kệ
                        </button>
                      )}
                      {c.status === 'ReceivedAtCoreBin' && (
                        <button type="button" className="btn xs" onClick={() => transition(c.coreNo, 'inspect', 'Đã kiểm định đủ điều kiện BH')}>
                          Kiểm định BH
                        </button>
                      )}
                      {(c.status === 'ReceivedAtCoreBin' || c.status === 'InspectedForWarranty') && (
                        <button type="button" className="btn xs success" onClick={() => transition(c.coreNo, 'return-oem', 'Đã hoàn trả xác về hãng OEM')}>
                          Trả OEM
                        </button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {createOpen && (
        <Modal
          title="Tạo Phiếu Thu hồi Xác cũ (Core Return)"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" form="coreForm" className="btn sm">Lưu Phiếu Core</button>
            </>
          }
        >
          <form id="coreForm" onSubmit={submitNewCore}>
            <div className="form-grid">
              <div><label>Số RO *</label><input value={form.roNo} onChange={(e) => setForm({ ...form, roNo: e.target.value.toUpperCase() })} required /></div>
              <div><label>Số Phiếu lĩnh RO *</label><input value={form.reqNo} onChange={(e) => setForm({ ...form, reqNo: e.target.value.toUpperCase() })} required /></div>
              <div>
                <label>Phụ tùng bắt buộc Core *</label>
                <select value={form.sku} onChange={(e) => setForm({ ...form, sku: e.target.value })}>
                  {parts.map((p) => <option key={p.sku} value={p.sku}>{p.sku} — {p.name}</option>)}
                </select>
              </div>
              <div><label>Kỹ thuật viên *</label><input value={form.technicianName} onChange={(e) => setForm({ ...form, technicianName: e.target.value })} required /></div>
              <div><label>Số lượng</label><input type="number" min="1" value={form.qty} onChange={(e) => setForm({ ...form, qty: e.target.value })} /></div>
              <div><label>Mã kệ thu Core</label><input value={form.coreBinCode} onChange={(e) => setForm({ ...form, coreBinCode: e.target.value.toUpperCase() })} /></div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}
