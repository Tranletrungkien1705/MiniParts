import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';

const VI_STATUS = {
  Receiving: ['Đang tiếp nhận tại cổng kho', 'warning'],
  IQC_Inspecting: ['Đang kiểm tra chất lượng đầu vào', 'warning'],
  PutawayPending: ['Chờ cất hàng lên kệ', 'info'],
  Posted: ['Đã ghi sổ kho', 'primary'],
  Matched3Way: ['Đã đối khớp 3 chiều', 'success'],
  Matched: ['Khớp 3 chiều (≤ 0,5%)', 'success'],
  DiscrepancyBlocked: ['Lệch hóa đơn (Đang khóa)', 'danger'],
  Pending: ['Chờ đối khớp', 'secondary'],
  PendingFromTech: ['Chờ kỹ thuật viên nộp xác cũ', 'warning'],
  ReceivedAtCoreBin: ['Đã thu vào kệ xác cũ', 'info'],
  InspectedForWarranty: ['Đã kiểm định bảo hành', 'primary'],
  ReturnedToOem: ['Đã trả hãng sản xuất', 'success'],
  Scrapped: ['Thanh lý phế liệu', 'secondary'],
};

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== 1. PHIẾU NHẬP KHO, KIỂM TRA CHẤT LƯỢNG ĐẦU VÀO & CẤT HÀNG LÊN KỆ =====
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
              'Phieu nhap kho va Kiem tra chat luong dau vao',
              ['Số phiếu nhập', 'Đơn mua hàng', 'Nhà cung cấp', 'Kho nhận', 'Giá trị đạt', 'Số hóa đơn GTGT', 'Sai lệch 3 chiều (%)', 'Đối khớp', 'Trạng thái'],
              items.map((g) => [g.grnNo, g.poNo, g.supplierCode, g.warehouseCode, g.acceptedAmount, g.invoiceNo || '', g.variancePct, viStatusLabel(g.matchStatus), viStatusLabel(g.status)])
            )
          }
        >
          Xuất Excel phiếu nhập kho
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'PHIEU NHAP KHO - KIEM TRA CHAT LUONG DAU VAO & DOI KHOP 3 CHIEU',
              ['Số phiếu nhập', 'Đơn mua hàng', 'Nhà cung cấp', 'Kho nhận', 'Giá trị đạt', 'Đối khớp', 'Trạng thái'],
              items.map((g) => [g.grnNo, g.poNo, g.supplierCode, g.warehouseCode, fmtMoney(g.acceptedAmount), viStatusLabel(g.matchStatus), viStatusLabel(g.status)])
            )
          }
        >
          In PDF phiếu nhập kho
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tiếp nhận phiếu nhập kho từ đơn mua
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
          lotNo: l.lotNo || 'LO-KTCL',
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
      flash(true, `Đã lập phiếu nhập kho ${res.grnNo} từ đơn mua hàng ${res.poNo}.`);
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
      flash(true, `Đã chốt kết quả kiểm tra chất lượng đầu vào cho ${selected.grnNo}.`);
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
      flash(true, `Đã cất hàng lên kệ, ghi số lô và cập nhật giá vốn bình quân gia quyền cho ${selected.grnNo}.`);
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
      flash(r.matchStatus === 'Matched', `Đối khớp 3 chiều: ${viStatusLabel(r.matchStatus)} (sai lệch ${r.variancePct}%).`);
      await openDetail(selected.grnNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 260 }}>
          <label>Trạng thái phiếu nhập kho</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="IQC_Inspecting">Đang kiểm tra chất lượng đầu vào</option>
            <option value="PutawayPending">Chờ cất hàng lên kệ</option>
            <option value="Posted">Đã ghi sổ kho</option>
            <option value="Matched3Way">Đã đối khớp 3 chiều</option>
          </select>
        </div>
        <div className="muted">
          Quy trình: <b>Tiếp nhận đơn mua → Kiểm tra chất lượng đầu vào (tách hàng lỗi về khu cách ly Q1-01) → Cất hàng lên kệ &amp; tính giá vốn bình quân → Đối khớp 3 chiều (Đơn mua – Phiếu nhập – Hóa đơn)</b>.
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu nhập kho</th>
                <th>Đơn mua hàng / Nhà cung cấp</th>
                <th>Kho nhận</th>
                <th className="right">Giá trị đạt kiểm tra</th>
                <th>Hóa đơn GTGT</th>
                <th>Đối khớp 3 chiều</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((g) => (
                <tr key={g.id} {...rd(g, () => openDetail(g.grnNo))}>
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
                    <ViStatusBadge status={g.matchStatus} />
                    <div className="muted tnum">Sai lệch: {g.variancePct}%</div>
                  </td>
                  <td><ViStatusBadge status={g.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {selected && (
        <Drawer
          title={`Phiếu nhập kho & kiểm tra chất lượng ${selected.grnNo} (Đơn mua ${selected.poNo})`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>Đóng</button>
              {selected.status === 'IQC_Inspecting' && (
                <button type="button" className="btn info sm" onClick={saveIqc}>1. Chốt kiểm tra chất lượng &amp; phân kệ</button>
              )}
              {(selected.status === 'IQC_Inspecting' || selected.status === 'PutawayPending') && (
                <button type="button" className="btn success sm" onClick={postPutaway}>2. Cất hàng lên kệ &amp; tính giá vốn bình quân</button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item"><span className="k">Đơn mua hàng / Nhà cung cấp</span><span className="v mono">{selected.poNo} · {selected.supplierCode}</span></div>
            <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><ViStatusBadge status={selected.status} /></span></div>
            <div className="dl-item"><span className="k">Đối khớp 3 chiều</span><span className="v"><ViStatusBadge status={selected.matchStatus} /> ({selected.variancePct}%)</span></div>
            <div className="dl-item"><span className="k">Giá trị đạt kiểm tra</span><span className="v tnum"><b>{fmtMoney(selected.acceptedAmount)}</b></span></div>
          </div>

          <div className="table-wrap" style={{ marginBottom: 14 }}>
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng / Tên</th>
                  <th className="right">Số lượng đặt</th>
                  <th className="right">Đạt chất lượng</th>
                  <th className="right">Hàng lỗi (Khu cách ly)</th>
                  <th>Vị trí kệ / Số lô</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => {
                  const editable = selected.status === 'IQC_Inspecting';
                  return (
                    <tr key={l.id} {...rd(l)}>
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
              <div className="section-h">Đối khớp 3 chiều (Đơn mua hàng ↔ Phiếu nhập kho ↔ Hóa đơn nhà cung cấp)</div>
              <div className="form-grid" style={{ marginBottom: 10 }}>
                <div>
                  <label>Số hóa đơn GTGT nhà cung cấp</label>
                  <input value={matchInvNo} onChange={(e) => setMatchInvNo(e.target.value)} />
                </div>
                <div>
                  <label>Tổng tiền trên hóa đơn GTGT (đ)</label>
                  <input type="number" value={matchInvAmt} onChange={(e) => setMatchInvAmt(e.target.value)} />
                </div>
              </div>
              <button type="button" className="btn sm" onClick={run3WayMatch}>Chạy đối khớp 3 chiều (Ngưỡng ≤ 0,5%)</button>
            </div>
          )}
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tiếp nhận hàng cổng kho (Tạo phiếu nhập kho từ đơn mua)"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" form="grnForm" className="btn sm">Tạo phiếu nhập kho</button>
            </>
          }
        >
          <form id="grnForm" onSubmit={submitCreate}>
            <div style={{ marginBottom: 10 }}>
              <label>Chọn đơn mua hàng đang mở *</label>
              <select value={createPoNo || ''} onChange={(e) => setCreatePoNo(e.target.value)} required>
                <option value="">-- Chọn đơn mua hàng --</option>
                {pos.map((p) => (
                  <option key={p.poNo} value={p.poNo}>{p.poNo} — {p.supplierCode} ({fmtMoney(p.grandTotal)})</option>
                ))}
              </select>
            </div>
            <div>
              <label>Số hóa đơn / Phiếu giao nhà cung cấp (tùy chọn)</label>
              <input value={createInvNo} onChange={(e) => setCreateInvNo(e.target.value)} placeholder="VD: HD-NCC-260388" />
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 2. THU HỒI XÁC PHỤ TÙNG CŨ & PHỤ TÙNG BẢO HÀNH =====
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
              'Thu hoi xac phu tung cu',
              ['Số phiếu thu hồi', 'Phiếu sửa chữa', 'Mã phụ tùng', 'Tên phụ tùng', 'Kỹ thuật viên', 'Kệ xác cũ', 'Số lượng', 'Giá trị xác cũ', 'Hồ sơ bảo hành', 'Trạng thái'],
              items.map((c) => [c.coreNo, c.roNo, c.sku, c.partName, c.technicianName, c.coreBinCode, c.qty, c.coreValue, c.warrantyClaimNo || '', viStatusLabel(c.status)])
            )
          }
        >
          Xuất Excel thu hồi xác cũ
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'THEO DOI THU HOI XAC PHU TUNG CU & BAO HANH',
              ['Số phiếu thu hồi', 'Phiếu sửa chữa', 'Mã phụ tùng', 'Kỹ thuật viên', 'Giá trị xác cũ', 'Trạng thái'],
              items.map((c) => [c.coreNo, c.roNo, c.sku, c.technicianName, fmtMoney(c.coreValue), viStatusLabel(c.status)])
            )
          }
        >
          In PDF thu hồi xác cũ
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Ghi nhận phiếu thu hồi xác cũ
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
      flash(true, 'Đã tạo phiếu theo dõi thu hồi xác phụ tùng cũ.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 260 }}>
          <label>Trạng thái thu hồi xác cũ</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="PendingFromTech">Chờ kỹ thuật viên nộp xác cũ</option>
            <option value="ReceivedAtCoreBin">Đã thu vào kệ xác cũ</option>
            <option value="InspectedForWarranty">Đã kiểm định bảo hành</option>
            <option value="ReturnedToOem">Đã trả hãng sản xuất</option>
          </select>
        </div>
        <div className="muted">
          Bắt buộc thu hồi xác phụ tùng cũ đối với ắc quy, pin xe điện, cụm đèn trước khi quyết toán đóng phiếu sửa chữa xưởng.
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu thu hồi</th>
                <th>Phiếu sửa chữa / Phiếu lĩnh</th>
                <th>Mã &amp; tên phụ tùng</th>
                <th>Kỹ thuật viên phụ trách</th>
                <th>Kệ xác cũ / Hồ sơ bảo hành</th>
                <th className="right">Số lượng / Giá trị xác</th>
                <th>Trạng thái</th>
                <th className="right">Xử lý</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((c) => (
                <tr key={c.id} {...rd(c)}>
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
                  <td><ViStatusBadge status={c.status} /></td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      {c.status === 'PendingFromTech' && (
                        <button type="button" className="btn xs info" onClick={() => transition(c.coreNo, 'receive', 'Đã thu xác cũ vào kệ lưu giữ')}>
                          Thu vào kệ
                        </button>
                      )}
                      {c.status === 'ReceivedAtCoreBin' && (
                        <button type="button" className="btn xs" onClick={() => transition(c.coreNo, 'inspect', 'Đã kiểm định đủ điều kiện bảo hành')}>
                          Kiểm định bảo hành
                        </button>
                      )}
                      {(c.status === 'ReceivedAtCoreBin' || c.status === 'InspectedForWarranty') && (
                        <button type="button" className="btn xs success" onClick={() => transition(c.coreNo, 'return-oem', 'Đã hoàn trả xác về hãng sản xuất')}>
                          Trả về hãng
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
          title="Tạo phiếu thu hồi xác phụ tùng cũ"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" form="coreForm" className="btn sm">Lưu phiếu thu hồi</button>
            </>
          }
        >
          <form id="coreForm" onSubmit={submitNewCore}>
            <div className="form-grid">
              <div><label>Số phiếu sửa chữa *</label><input value={form.roNo} onChange={(e) => setForm({ ...form, roNo: e.target.value.toUpperCase() })} required /></div>
              <div><label>Số phiếu lĩnh xưởng *</label><input value={form.reqNo} onChange={(e) => setForm({ ...form, reqNo: e.target.value.toUpperCase() })} required /></div>
              <div>
                <label>Phụ tùng bắt buộc thu hồi xác *</label>
                <select value={form.sku || ''} onChange={(e) => setForm({ ...form, sku: e.target.value })}>
                  <option value="">-- Chọn phụ tùng --</option>
                  {parts.map((p) => <option key={p.sku} value={p.sku}>{p.sku} — {p.name}</option>)}
                </select>
              </div>
              <div><label>Kỹ thuật viên *</label><input value={form.technicianName} onChange={(e) => setForm({ ...form, technicianName: e.target.value })} required /></div>
              <div><label>Số lượng</label><input type="number" min="1" value={form.qty} onChange={(e) => setForm({ ...form, qty: e.target.value })} /></div>
              <div><label>Mã kệ thu hồi xác cũ</label><input value={form.coreBinCode} onChange={(e) => setForm({ ...form, coreBinCode: e.target.value.toUpperCase() })} /></div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}
