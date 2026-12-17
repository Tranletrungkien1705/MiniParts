import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtDT, fmtMoney } from '../api';
import { Drawer, Modal, PaginationBar, usePagination, rd } from '../components/UiComponents';

const VI_STATUS = {
  Requested: ['Yêu cầu mới', 'warning'],
  Reserved: ['Đã giữ tồn', 'info'],
  Issued: ['Đã xuất xưởng', 'success'],
  ReturnedUnused: ['Đã trả lại thừa', 'primary'],
  Cancelled: ['Đã hủy', 'danger'],
  Draft: ['Bản nháp', 'secondary'],
  InTransit: ['Đang vận chuyển', 'info'],
  Received: ['Đã nhận đủ', 'success'],
  Discrepancy: ['Nhận có sai lệch', 'danger'],
  Scheduled: ['Đã lên lịch kiểm kê', 'secondary'],
  Counting: ['Đang đếm mù', 'warning'],
  Submitted: ['Chờ duyệt chênh lệch', 'info'],
  Approved: ['Đã duyệt', 'success'],
  Rejected: ['Yêu cầu đếm lại', 'danger'],
};

const VI_PRIORITY = {
  VOR: 'Khẩn cấp xe nằm xưởng',
  PM: 'Bảo dưỡng định kỳ',
  Normal: 'Bình thường',
};

function viStatusLabel(code) {
  return VI_STATUS[code]?.[0] || code || '—';
}

function viPriorityLabel(code) {
  return VI_PRIORITY[code] || code || '—';
}

function ViStatusBadge({ status }) {
  const [label, cls] = VI_STATUS[status] || [status || '—', 'secondary'];
  return <span className={`badge ${cls}`}>{label}</span>;
}

// ===== 1. LĨNH PHỤ TÙNG THEO PHIẾU SỬA CHỮA XƯỞNG =====
export function WorkshopReqPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [parts, setParts] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [q, setQ] = useState('');
  const [selected, setSelected] = useState(null);
  const [returnInputs, setReturnInputs] = useState({});
  const [coreInputs, setCoreInputs] = useState({});
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({
    roNo: 'RO26030109',
    vin: '',
    licensePlate: '30K-668.88',
    vehicleModel: 'Tucson NX4',
    advisorName: 'Lê Thị Hương',
    technicianName: 'Nguyễn Văn Hùng',
    priority: 'VOR',
    warehouseCode: 'KHO-PT01',
    note: '',
    lines: [{ sku: 'PT-OIL-5W30', qty: 2 }],
  });

  async function load() {
    try {
      const [res, ptRes] = await Promise.all([
        api(`/api/v1/workshop-reqs?status=${encodeURIComponent(statusFilter)}&q=${encodeURIComponent(q)}`),
        api('/api/parts?pageSize=200'),
      ]);
      setItems(res.items || []);
      setParts(ptRes.items || []);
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
              'Phieu linh phu tung Xuong sua chua',
              ['Số phiếu lĩnh', 'Phiếu sửa chữa', 'Biển số', 'Dòng xe', 'Cố vấn dịch vụ', 'Kỹ thuật viên', 'Mức ưu tiên', 'Trạng thái', 'Giá vốn', 'Giá bán'],
              items.map((w) => [w.reqNo, w.roNo, w.licensePlate || '', w.vehicleModel || '', w.advisorName, w.technicianName, viPriorityLabel(w.priority), viStatusLabel(w.status), w.totalCost, w.totalSell])
            )
          }
        >
          Xuất Excel phiếu lĩnh xưởng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'PHIEU LINH PHU TUNG XUONG DICH VU',
              ['Số phiếu lĩnh', 'Phiếu sửa chữa', 'Biển số', 'Kỹ thuật viên', 'Mức ưu tiên', 'Trạng thái', 'Giá trị bán'],
              items.map((w) => [w.reqNo, w.roNo, w.licensePlate || '—', w.technicianName, viPriorityLabel(w.priority), viStatusLabel(w.status), fmtMoney(w.totalSell)])
            )
          }
        >
          In PDF phiếu lĩnh xưởng
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo phiếu lĩnh xưởng
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function openDetail(reqNo) {
    try {
      const d = await api(`/api/v1/workshop-reqs/${encodeURIComponent(reqNo)}`);
      setSelected(d);
      const ret = {};
      const core = {};
      (d.lines || []).forEach((l) => {
        ret[l.sku] = 0;
        core[l.sku] = !!l.coreReturned;
      });
      setReturnInputs(ret);
      setCoreInputs(core);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function act(reqNo, action, msg) {
    try {
      await api(`/api/v1/workshop-reqs/${encodeURIComponent(reqNo)}/${action}`, { method: 'POST' });
      flash(true, msg);
      await openDetail(reqNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitReturn() {
    if (!selected) return;
    try {
      const lines = (selected.lines || []).map((l) => ({
        sku: l.sku,
        returnQty: Number(returnInputs[l.sku] || 0),
        coreReturned: !!coreInputs[l.sku],
      }));
      await api(`/api/v1/workshop-reqs/${encodeURIComponent(selected.reqNo)}/return-unused`, {
        method: 'POST',
        body: { lines, note: 'Hoàn trả phụ tùng thừa và cập nhật thu hồi xác cũ' },
      });
      flash(true, `Đã cập nhật hoàn trả phụ tùng và thu hồi xác cũ cho ${selected.reqNo}.`);
      await openDetail(selected.reqNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitCreate(e) {
    e.preventDefault();
    try {
      await api('/api/v1/workshop-reqs', {
        method: 'POST',
        body: {
          ...form,
          lines: form.lines.map((l) => ({ sku: l.sku, qty: Number(l.qty || 1) })),
        },
      });
      setCreateOpen(false);
      flash(true, 'Đã tạo phiếu yêu cầu lĩnh phụ tùng xưởng mới.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm số phiếu / Phiếu sửa chữa / Biển số / Kỹ thuật viên</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: RO2603, 30K-451..." />
        </div>
        <div className="f-item" style={{ maxWidth: 230 }}>
          <label>Trạng thái lĩnh phụ tùng xưởng</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="Requested">Yêu cầu mới</option>
            <option value="Reserved">Đã giữ tồn</option>
            <option value="Issued">Đã xuất xưởng</option>
            <option value="ReturnedUnused">Đã trả lại thừa</option>
            <option value="Cancelled">Đã hủy</option>
          </select>
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Tìm / Lọc
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu / Phiếu sửa chữa</th>
                <th>Xe / Biển số</th>
                <th>Cố vấn dịch vụ / Kỹ thuật viên</th>
                <th>Mức ưu tiên</th>
                <th className="right">Giá vốn / Giá bán</th>
                <th>Xác phụ tùng cũ</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((w) => (
                <tr key={w.id} {...rd(w, () => openDetail(w.reqNo))}>
                  <td className="mono">
                    <b>{w.reqNo}</b>
                    <div className="muted">{w.roNo}</div>
                  </td>
                  <td>
                    <b>{w.licensePlate || '—'}</b> · {w.vehicleModel || '—'}
                    <div className="muted mono">{w.vin || ''}</div>
                  </td>
                  <td>
                    {w.advisorName}
                    <div className="muted">Kỹ thuật viên: {w.technicianName}</div>
                  </td>
                  <td>
                    <span className={`badge ${w.priority === 'VOR' ? 'danger' : 'info'}`}>{viPriorityLabel(w.priority)}</span>
                  </td>
                  <td className="right tnum">
                    {fmtMoney(w.totalCost)}
                    <div className="muted">{fmtMoney(w.totalSell)}</div>
                  </td>
                  <td>
                    {w.corePendingCount > 0 ? <span className="badge warning">Nợ {w.corePendingCount} xác cũ</span> : <span className="muted">—</span>}
                  </td>
                  <td>
                    <ViStatusBadge status={w.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {selected && (
        <Drawer
          title={`Phiếu lĩnh phụ tùng xưởng ${selected.reqNo} (${selected.roNo})`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              {selected.status === 'Requested' && (
                <>
                  <button type="button" className="btn info sm" onClick={() => act(selected.reqNo, 'reserve', 'Đã giữ tồn tại kệ cho phiếu sửa chữa.')}>
                    1. Giữ tồn tại kệ
                  </button>
                  <button type="button" className="btn success sm" onClick={() => act(selected.reqNo, 'issue', 'Đã xuất kho cho kỹ thuật viên.')}>
                    Xuất ngay cho xưởng
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.reqNo, 'cancel', 'Đã hủy phiếu lĩnh.')}>
                    Hủy phiếu
                  </button>
                </>
              )}
              {selected.status === 'Reserved' && (
                <>
                  <button type="button" className="btn success sm" onClick={() => act(selected.reqNo, 'issue', 'Đã xuất kho cho kỹ thuật viên.')}>
                    2. Xuất kho cho kỹ thuật viên
                  </button>
                  <button type="button" className="btn danger sm" onClick={() => act(selected.reqNo, 'cancel', 'Đã hủy giữ chỗ và hoàn khả dụng.')}>
                    Hủy giữ chỗ
                  </button>
                </>
              )}
              {(selected.status === 'Issued' || selected.status === 'ReturnedUnused') && (
                <button type="button" className="btn warning sm" onClick={submitReturn}>
                  3. Xác nhận hoàn trả thừa &amp; thu xác cũ
                </button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Phiếu sửa chữa / Xe</span>
              <span className="v">
                <b>{selected.roNo}</b> · {selected.licensePlate || '—'}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Kỹ thuật viên / Cố vấn dịch vụ</span>
              <span className="v">
                {selected.technicianName} / {selected.advisorName}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <ViStatusBadge status={selected.status} />
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Ngày tạo</span>
              <span className="v mono">{fmtDT(selected.createdAt)}</span>
            </div>
          </div>

          <div className="section-h">Danh mục phụ tùng lĩnh theo phiếu sửa chữa</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng / Vị trí kệ</th>
                  <th className="right">Yêu cầu</th>
                  <th className="right">Giữ tồn</th>
                  <th className="right">Đã xuất</th>
                  <th className="right">Đã trả</th>
                  {(selected.status === 'Issued' || selected.status === 'ReturnedUnused') && (
                    <>
                      <th className="right">Trả thừa</th>
                      <th>Thu xác cũ</th>
                    </>
                  )}
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => {
                  const maxRet = Math.max(0, l.issuedQty - l.returnedQty);
                  return (
                    <tr key={l.id} {...rd(l)}>
                      <td>
                        <b className="mono">{l.sku}</b> · <span className="muted">{l.locationBin || '—'}</span>
                        <div className="muted">{l.partName}</div>
                      </td>
                      <td className="right tnum">{l.requestedQty}</td>
                      <td className="right tnum">{l.reservedQty}</td>
                      <td className="right tnum">
                        <b>{l.issuedQty}</b>
                      </td>
                      <td className="right tnum">{l.returnedQty}</td>
                      {(selected.status === 'Issued' || selected.status === 'ReturnedUnused') && (
                        <>
                          <td className="right">
                            <input
                              type="number"
                              min="0"
                              max={maxRet}
                              value={returnInputs[l.sku] ?? 0}
                              onChange={(e) => setReturnInputs({ ...returnInputs, [l.sku]: Number(e.target.value) })}
                              style={{ width: 68, textAlign: 'right' }}
                            />
                          </td>
                          <td>
                            {l.requiresCoreReturn ? (
                              <label className="row">
                                <input
                                  type="checkbox"
                                  checked={!!coreInputs[l.sku]}
                                  onChange={(e) => setCoreInputs({ ...coreInputs, [l.sku]: e.target.checked })}
                                />
                                <span>Đã thu</span>
                              </label>
                            ) : (
                              <span className="muted">Không</span>
                            )}
                          </td>
                        </>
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
          title="Tạo phiếu lĩnh phụ tùng theo phiếu sửa chữa xưởng"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="wrForm" className="btn sm">
                Tạo phiếu lĩnh
              </button>
            </>
          }
        >
          <form id="wrForm" onSubmit={submitCreate}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Số phiếu sửa chữa xưởng *</label>
                <input value={form.roNo} onChange={(e) => setForm({ ...form, roNo: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Biển số xe</label>
                <input value={form.licensePlate} onChange={(e) => setForm({ ...form, licensePlate: e.target.value.toUpperCase() })} />
              </div>
              <div>
                <label>Dòng xe</label>
                <input value={form.vehicleModel} onChange={(e) => setForm({ ...form, vehicleModel: e.target.value })} />
              </div>
              <div>
                <label>Số khung xe</label>
                <input value={form.vin} onChange={(e) => setForm({ ...form, vin: e.target.value.toUpperCase() })} />
              </div>
              <div>
                <label>Cố vấn dịch vụ *</label>
                <input value={form.advisorName} onChange={(e) => setForm({ ...form, advisorName: e.target.value })} required />
              </div>
              <div>
                <label>Kỹ thuật viên *</label>
                <input value={form.technicianName} onChange={(e) => setForm({ ...form, technicianName: e.target.value })} required />
              </div>
              <div>
                <label>Mức ưu tiên</label>
                <select value={form.priority} onChange={(e) => setForm({ ...form, priority: e.target.value })}>
                  <option value="VOR">Đơn khẩn cấp xe nằm xưởng</option>
                  <option value="PM">Bảo dưỡng định kỳ</option>
                  <option value="Normal">Bình thường</option>
                </select>
              </div>
            </div>
            <div className="section-h">Phụ tùng yêu cầu</div>
            {form.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku || ''}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, sku: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                >
                  <option value="">-- Chọn phụ tùng --</option>
                  {parts.map((p) => (
                    <option key={p.sku} value={p.sku}>
                      {p.sku} — {p.name} (Khả dụng: {p.availableQty})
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
              onClick={() => setForm({ ...form, lines: [...form.lines, { sku: parts[0]?.sku || 'PT-FILTER-OIL', qty: 1 }] })}
            >
              + Thêm dòng phụ tùng
            </button>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 2. ĐIỀU CHUYỂN LIÊN KHO =====
export function TransfersPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [parts, setParts] = useState([]);
  const [statusFilter, setStatusFilter] = useState('');
  const [selected, setSelected] = useState(null);
  const [xmlPreview, setXmlPreview] = useState(null);
  const [recInputs, setRecInputs] = useState({});
  const [discNote, setDiscNote] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({
    fromWarehouseCode: 'KHO-PT01',
    toWarehouseCode: 'KHO-PT02',
    carrierName: 'Vận tải Bắc Trung Nam',
    trackingNo: '',
    note: '',
    lines: [{ sku: 'PT-OIL-5W30', qty: 10 }],
  });

  async function load() {
    try {
      const [trRes, whRes, ptRes] = await Promise.all([
        api(`/api/v1/transfers?status=${encodeURIComponent(statusFilter)}`),
        api('/api/v1/master/warehouses'),
        api('/api/parts?pageSize=200'),
      ]);
      setItems(trRes.items || []);
      setWarehouses(whRes.items || []);
      setParts(ptRes.items || []);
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
              'Lenh dieu chuyen lien kho',
              ['Số phiếu', 'Từ kho', 'Đến kho', 'Đơn vị vận chuyển', 'Mã vận đơn', 'Số lượng gửi', 'Số lượng nhận', 'Giá trị vốn', 'Trạng thái'],
              items.map((t) => [t.transferNo, t.fromWarehouseCode, t.toWarehouseCode, t.carrierName || '', t.trackingNo || '', t.sentQty, t.receivedQty, t.totalValue, viStatusLabel(t.status)])
            )
          }
        >
          Xuất Excel điều chuyển
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'LENH DIEU CHUYEN KHO NOI BO',
              ['Số phiếu', 'Từ kho', 'Đến kho', 'Vận chuyển', 'Gửi / Nhận', 'Giá trị vốn', 'Trạng thái'],
              items.map((t) => [t.transferNo, t.fromWarehouseCode, t.toWarehouseCode, t.carrierName || '—', `${t.sentQty}/${t.receivedQty}`, fmtMoney(t.totalValue), viStatusLabel(t.status)])
            )
          }
        >
          In PDF điều chuyển
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo lệnh điều chuyển
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function openDetail(trNo) {
    try {
      const d = await api(`/api/v1/transfers/${encodeURIComponent(trNo)}`);
      setSelected(d);
      const init = {};
      (d.lines || []).forEach((l) => {
        init[l.sku] = { receivedQty: l.sentQty, damagedQty: 0 };
      });
      setRecInputs(init);
      setDiscNote(d.discrepancyNote || '');
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function openPxkXml(trNo) {
    try {
      const d = await api(`/api/v1/invoices/tt78/transfer/${encodeURIComponent(trNo)}/xml`);
      setXmlPreview(d);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function dispatch(trNo) {
    try {
      await api(`/api/v1/transfers/${encodeURIComponent(trNo)}/dispatch`, { method: 'POST' });
      flash(true, `Đã xuất kho nguồn sang trạng thái đang vận chuyển cho ${trNo}.`);
      await openDetail(trNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function receive(trNo) {
    try {
      const lines = (selected.lines || []).map((l) => ({
        sku: l.sku,
        receivedQty: Number(recInputs[l.sku]?.receivedQty ?? l.sentQty),
        damagedQty: Number(recInputs[l.sku]?.damagedQty ?? 0),
      }));
      const res = await api(`/api/v1/transfers/${encodeURIComponent(trNo)}/receive`, {
        method: 'POST',
        body: { lines, discrepancyNote: discNote || null },
      });
      flash(true, `Đã kiểm nhận ${trNo} — trạng thái: ${viStatusLabel(res.status)}.`);
      await openDetail(trNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createTransfer(e) {
    e.preventDefault();
    try {
      await api('/api/v1/transfers', {
        method: 'POST',
        body: { ...form, lines: form.lines.map((l) => ({ sku: l.sku, qty: Number(l.qty || 1) })) },
      });
      setCreateOpen(false);
      flash(true, 'Đã tạo lệnh điều chuyển ở trạng thái bản nháp.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 250 }}>
          <label>Trạng thái điều chuyển</label>
          <select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">Tất cả</option>
            <option value="Draft">Bản nháp</option>
            <option value="InTransit">Đang vận chuyển</option>
            <option value="Received">Đã nhận đủ</option>
            <option value="Discrepancy">Nhận có sai lệch</option>
            <option value="Cancelled">Đã hủy</option>
          </select>
        </div>
        <div className="muted">
          Quy trình: <b>Bản nháp → Đang vận chuyển (xuất kho nguồn) → Đã nhận đủ / Có sai lệch (nhập kho đích)</b>.
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu</th>
                <th>Tuyến kho (Nguồn → Đích)</th>
                <th>Đơn vị vận chuyển</th>
                <th className="right">Số lượng gửi / nhận</th>
                <th className="right">Giá trị vốn</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((t) => (
                <tr key={t.id} {...rd(t, () => openDetail(t.transferNo))}>
                  <td className="mono">
                    <b>{t.transferNo}</b>
                  </td>
                  <td className="mono">
                    <b>{t.fromWarehouseCode}</b> → <b>{t.toWarehouseCode}</b>
                  </td>
                  <td>
                    {t.carrierName || '—'}
                    <div className="muted mono">{t.trackingNo || ''}</div>
                  </td>
                  <td className="right tnum">
                    {t.sentQty} / <b>{t.receivedQty}</b>
                  </td>
                  <td className="right tnum">{fmtMoney(t.totalValue)}</td>
                  <td className="mono">{fmtDT(t.createdAt)}</td>
                  <td>
                    <ViStatusBadge status={t.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {selected && (
        <Drawer
          title={`Điều chuyển ${selected.transferNo}`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              <button type="button" className="btn ghost sm" onClick={() => openPxkXml(selected.transferNo)}>
                Xem phiếu xuất kho vận chuyển nội bộ XML
              </button>
              {selected.status === 'Draft' && (
                <button type="button" className="btn info sm" onClick={() => dispatch(selected.transferNo)}>
                  1. Xuất kho đang vận chuyển
                </button>
              )}
              {selected.status === 'InTransit' && (
                <button type="button" className="btn success sm" onClick={() => receive(selected.transferNo)}>
                  2. Xác nhận kho đích đã nhận hàng
                </button>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Tuyến điều chuyển</span>
              <span className="v mono">
                {selected.fromWarehouseCode} → {selected.toWarehouseCode}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <ViStatusBadge status={selected.status} />
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Nhà xe / Vận đơn</span>
              <span className="v">
                {selected.carrierName || '—'} · {selected.trackingNo || '—'}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Giá trị vốn</span>
              <span className="v tnum">
                <b>{fmtMoney(selected.totalValue)}</b>
              </span>
            </div>
          </div>

          {selected.discrepancyNote && <div className="login-err" style={{ marginBottom: 12 }}>Biên bản sai lệch: {selected.discrepancyNote}</div>}

          <div className="section-h">Chi tiết phụ tùng điều chuyển</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng / Tên</th>
                  <th className="right">Số lượng gửi</th>
                  <th className="right">Đã nhận</th>
                  <th className="right">Hỏng / Thiếu</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => (
                  <tr key={l.id} {...rd(l)}>
                    <td>
                      <b className="mono">{l.sku}</b>
                      <div className="muted">{l.partName}</div>
                    </td>
                    <td className="right tnum">{l.sentQty}</td>
                    <td className="right tnum">
                      {selected.status === 'InTransit' ? (
                        <input
                          type="number"
                          min="0"
                          max={l.sentQty}
                          value={recInputs[l.sku]?.receivedQty ?? l.sentQty}
                          onChange={(e) =>
                            setRecInputs({
                              ...recInputs,
                              [l.sku]: { ...recInputs[l.sku], receivedQty: Number(e.target.value) },
                            })
                          }
                          style={{ width: 72, textAlign: 'right' }}
                        />
                      ) : (
                        <b>{l.receivedQty}</b>
                      )}
                    </td>
                    <td className="right tnum">
                      {selected.status === 'InTransit' ? (
                        <input
                          type="number"
                          min="0"
                          max={l.sentQty}
                          value={recInputs[l.sku]?.damagedQty ?? 0}
                          onChange={(e) =>
                            setRecInputs({
                              ...recInputs,
                              [l.sku]: { ...recInputs[l.sku], damagedQty: Number(e.target.value) },
                            })
                          }
                          style={{ width: 72, textAlign: 'right' }}
                        />
                      ) : (
                        l.damagedQty
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {selected.status === 'InTransit' && (
            <div style={{ marginTop: 12 }}>
              <label>Ghi chú biên bản nhận hàng (nếu thiếu hoặc hỏng)</label>
              <input value={discNote} onChange={(e) => setDiscNote(e.target.value)} placeholder="VD: Đủ 100% nguyên đai nguyên kiện..." />
            </div>
          )}
        </Drawer>
      )}

      {createOpen && (
        <Modal
          title="Tạo lệnh điều chuyển liên kho"
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="trForm" className="btn sm">
                Tạo lệnh điều chuyển
              </button>
            </>
          }
        >
          <form id="trForm" onSubmit={createTransfer}>
            <div className="form-grid" style={{ marginBottom: 12 }}>
              <div>
                <label>Kho xuất (Nguồn) *</label>
                <select value={form.fromWarehouseCode || ''} onChange={(e) => setForm({ ...form, fromWarehouseCode: e.target.value })}>
                  <option value="">-- Chọn kho xuất --</option>
                  {warehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code} — {w.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Kho nhận (Đích) *</label>
                <select value={form.toWarehouseCode || ''} onChange={(e) => setForm({ ...form, toWarehouseCode: e.target.value })}>
                  <option value="">-- Chọn kho nhận --</option>
                  {warehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code} — {w.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Đơn vị vận chuyển</label>
                <input value={form.carrierName} onChange={(e) => setForm({ ...form, carrierName: e.target.value })} />
              </div>
              <div>
                <label>Mã vận đơn</label>
                <input value={form.trackingNo} onChange={(e) => setForm({ ...form, trackingNo: e.target.value })} placeholder="VD: VT-260388" />
              </div>
            </div>
            <div className="section-h">Phụ tùng điều chuyển</div>
            {form.lines.map((ln, idx) => (
              <div className="row" key={idx} style={{ marginBottom: 8 }}>
                <select
                  style={{ flex: 2 }}
                  value={ln.sku || ''}
                  onChange={(e) => {
                    const next = [...form.lines];
                    next[idx] = { ...ln, sku: e.target.value };
                    setForm({ ...form, lines: next });
                  }}
                >
                  <option value="">-- Chọn phụ tùng --</option>
                  {parts.map((p) => (
                    <option key={p.sku} value={p.sku}>
                      {p.sku} — {p.name} (Khả dụng: {p.availableQty})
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
              </div>
            ))}
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => setForm({ ...form, lines: [...form.lines, { sku: parts[0]?.sku || 'PT-OIL-5W30', qty: 5 }] })}
            >
              + Thêm dòng
            </button>
          </form>
        </Modal>
      )}

      {xmlPreview && (
        <Modal title={`Phiếu xuất kho kiêm vận chuyển nội bộ (03/XKNB) — ${xmlPreview.docNo}`} onClose={() => setXmlPreview(null)}>
          <div className="row" style={{ marginBottom: 10 }}>
            <span className="badge primary">Mẫu số: {xmlPreview.mauSo}</span>
            <span className="badge success">{xmlPreview.passedAll ? 'Đạt chuẩn Thông tư 78' : 'Cảnh báo'}</span>
          </div>
          <pre style={{ maxHeight: 320, overflow: 'auto', padding: 10, background: '#0f172a', color: '#e2e8f0', borderRadius: 8, fontSize: 11.5 }}>{xmlPreview.xml}</pre>
        </Modal>
      )}
    </>
  );
}

// ===== 3. KIỂM KÊ CHU KỲ & DUYỆT HAO HỤT =====
export function CycleCountPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [selected, setSelected] = useState(null);
  const [countInputs, setCountInputs] = useState({});
  const [reasonInputs, setReasonInputs] = useState({});
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ warehouseCode: 'KHO-PT01', abcScope: 'A', blindCount: true, note: 'Kiểm kê chu kỳ định kỳ' });

  async function load() {
    try {
      const [ccRes, whRes] = await Promise.all([api('/api/v1/cycle-counts'), api('/api/v1/master/warehouses')]);
      setItems(ccRes.items || []);
      setWarehouses(whRes.items || []);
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
              'Kiem ke chu ky va Hao hut',
              ['Số phiếu', 'Kho', 'Nhóm ABC', 'Đếm mù', 'Chênh lệch tồn thực tế', 'Giá trị chênh lệch', 'Trạng thái'],
              items.map((c) => [c.countNo, c.warehouseCode, c.abcScope, c.blindCount ? 'Có' : 'Không', c.totalVarianceQty, c.totalVarianceValue, viStatusLabel(c.status)])
            )
          }
        >
          Xuất Excel kiểm kê
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BIEN BAN KIEM KE CHU KY & HAO HUT',
              ['Số phiếu', 'Kho', 'Nhóm ABC', 'Chênh lệch SL', 'Giá trị lệch', 'Trạng thái'],
              items.map((c) => [c.countNo, c.warehouseCode, c.abcScope, c.totalVarianceQty, fmtMoney(c.totalVarianceValue), viStatusLabel(c.status)])
            )
          }
        >
          In PDF kiểm kê
        </button>
        <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
          + Tạo đợt kiểm kê
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function openDetail(countNo) {
    try {
      const d = await api(`/api/v1/cycle-counts/${encodeURIComponent(countNo)}`);
      setSelected(d);
      const ci = {};
      const ri = {};
      (d.lines || []).forEach((l) => {
        ci[l.sku] = l.countedQty;
        ri[l.sku] = l.reason || '';
      });
      setCountInputs(ci);
      setReasonInputs(ri);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function createSheet(e) {
    e.preventDefault();
    try {
      await api('/api/v1/cycle-counts', { method: 'POST', body: form });
      setCreateOpen(false);
      flash(true, 'Đã tạo đợt kiểm kê mới.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function startCount(countNo) {
    try {
      await api(`/api/v1/cycle-counts/${encodeURIComponent(countNo)}/start`, { method: 'POST' });
      flash(true, `Đã mở phiên đếm mù và khóa kệ kiểm kê cho ${countNo}.`);
      await openDetail(countNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function submitCounts() {
    try {
      const lines = (selected.lines || []).map((l) => ({
        sku: l.sku,
        countedQty: Number(countInputs[l.sku] ?? 0),
        reason: reasonInputs[l.sku] || '',
      }));
      await api(`/api/v1/cycle-counts/${encodeURIComponent(selected.countNo)}/submit`, {
        method: 'POST',
        body: { lines },
      });
      flash(true, `Đã nộp số liệu kiểm đếm ${selected.countNo}.`);
      await openDetail(selected.countNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  async function approve(approveFlag) {
    try {
      await api(`/api/v1/cycle-counts/${encodeURIComponent(selected.countNo)}/approve`, {
        method: 'POST',
        body: { approve: approveFlag, approvedBy: 'Kế toán trưởng' },
      });
      flash(true, approveFlag ? `Đã duyệt chênh lệch và cập nhật sổ kho cho ${selected.countNo}.` : `Đã từ chối, yêu cầu đếm lại ${selected.countNo}.`);
      await openDetail(selected.countNo);
      load();
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  return (
    <>
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số phiếu</th>
                <th>Kho / Phạm vi nhóm ABC</th>
                <th>Chế độ kiểm đếm</th>
                <th className="right">Số dòng phụ tùng</th>
                <th className="right">Chênh lệch tồn thực tế</th>
                <th className="right">Giá trị hao hụt / dư</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((c) => (
                <tr key={c.id} {...rd(c, () => openDetail(c.countNo))}>
                  <td className="mono">
                    <b>{c.countNo}</b>
                  </td>
                  <td>
                    <b className="mono">{c.warehouseCode}</b> · Nhóm <b>{c.abcScope === 'All' ? 'Tất cả' : c.abcScope}</b>
                  </td>
                  <td>{c.blindCount ? <span className="badge info">Đếm mù</span> : <span className="badge secondary">Kiểm đếm thường</span>}</td>
                  <td className="right tnum">{c.lineCount}</td>
                  <td className="right tnum">
                    <b style={{ color: c.totalVarianceQty < 0 ? 'var(--err)' : c.totalVarianceQty > 0 ? 'var(--ok)' : 'inherit' }}>
                      {c.totalVarianceQty > 0 ? `+${c.totalVarianceQty}` : c.totalVarianceQty}
                    </b>
                  </td>
                  <td className="right tnum">{fmtMoney(c.totalVarianceValue)}</td>
                  <td className="mono">{fmtDT(c.createdAt)}</td>
                  <td>
                    <ViStatusBadge status={c.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>

      {selected && (
        <Drawer
          title={`Kiểm kê ${selected.countNo} (${selected.warehouseCode})`}
          onClose={() => setSelected(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSelected(null)}>
                Đóng
              </button>
              {selected.status === 'Scheduled' && (
                <button type="button" className="btn info sm" onClick={() => startCount(selected.countNo)}>
                  1. Bắt đầu đếm mù
                </button>
              )}
              {(selected.status === 'Scheduled' || selected.status === 'Counting' || selected.status === 'Rejected') && (
                <button type="button" className="btn sm" onClick={submitCounts}>
                  2. Nộp kết quả kiểm đếm
                </button>
              )}
              {selected.status === 'Submitted' && (
                <>
                  <button type="button" className="btn danger sm" onClick={() => approve(false)}>
                    Yêu cầu đếm lại
                  </button>
                  <button type="button" className="btn success sm" onClick={() => approve(true)}>
                    3. Duyệt hao hụt &amp; chốt sổ kho
                  </button>
                </>
              )}
            </>
          }
        >
          <div className="dl">
            <div className="dl-item">
              <span className="k">Trạng thái</span>
              <span className="v">
                <ViStatusBadge status={selected.status} />
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Phạm vi / Chế độ đếm</span>
              <span className="v">
                Nhóm {selected.abcScope === 'All' ? 'Tất cả' : selected.abcScope} · {selected.blindCount ? 'Đếm mù (ẩn tồn sổ sách)' : 'Hiện tồn sổ sách'}
              </span>
            </div>
            <div className="dl-item">
              <span className="k">Chênh lệch tồn thực tế</span>
              <span className="v tnum">
                {selected.totalVarianceQty === null ? 'Đang ẩn (Chế độ đếm mù)' : `${selected.totalVarianceQty} đơn vị (${fmtMoney(selected.totalVarianceValue)})`}
              </span>
            </div>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã phụ tùng / Vị trí kệ</th>
                  <th className="right">Tồn sổ sách</th>
                  <th className="right">Thực đếm</th>
                  <th className="right">Chênh lệch</th>
                  <th>Ghi chú nguyên nhân</th>
                </tr>
              </thead>
              <tbody>
                {(selected.lines || []).map((l) => {
                  const editable = selected.status === 'Scheduled' || selected.status === 'Counting' || selected.status === 'Rejected';
                  return (
                    <tr key={l.id} {...rd(l)}>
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
                        {l.varianceQty === null ? '•••' : <b style={{ color: l.varianceQty < 0 ? 'var(--err)' : l.varianceQty > 0 ? 'var(--ok)' : 'inherit' }}>{l.varianceQty}</b>}
                      </td>
                      <td>
                        {editable ? (
                          <input
                            value={reasonInputs[l.sku] || ''}
                            onChange={(e) => setReasonInputs({ ...reasonInputs, [l.sku]: e.target.value })}
                            placeholder="Nhập lý do chênh lệch..."
                          />
                        ) : (
                          l.reason || '—'
                        )}
                      </td>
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
          title="Tạo đợt kiểm kê chu kỳ"
          small
          onClose={() => setCreateOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>
                Hủy
              </button>
              <button type="submit" form="ccForm" className="btn sm">
                Tạo phiếu kiểm kê
              </button>
            </>
          }
        >
          <form id="ccForm" onSubmit={createSheet}>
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
              <label>Ghi chú đợt kiểm kê</label>
              <input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} />
            </div>
            <label className="row" style={{ cursor: 'pointer' }}>
              <input type="checkbox" checked={form.blindCount} onChange={(e) => setForm({ ...form, blindCount: e.target.checked })} />
              <span>Chế độ đếm mù (khóa kệ khi kiểm kê &amp; ẩn tồn sổ sách)</span>
            </label>
          </form>
        </Modal>
      )}
    </>
  );
}
