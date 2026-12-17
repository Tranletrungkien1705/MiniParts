import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtMoney } from '../api';
import { Modal, PaginationBar, StatusBadge, usePagination, rd } from '../components/UiComponents';

// ===== 1. KHO HÀNG & SƠ ĐỒ KỆ BIN =====
export function WarehousesBinsPage({ setSubbarActions, flash }) {
  const [tab, setTab] = useState('warehouses');
  const [warehouses, setWarehouses] = useState([]);
  const [bins, setBins] = useState([]);
  const [q, setQ] = useState('');
  const [whFilter, setWhFilter] = useState('');
  const [whModal, setWhModal] = useState(null);
  const [binModal, setBinModal] = useState(null);

  async function load() {
    try {
      const [wRes, bRes] = await Promise.all([
        api(`/api/v1/master/warehouses?q=${encodeURIComponent(q)}`),
        api(`/api/v1/master/bins?warehouseCode=${encodeURIComponent(whFilter)}&q=${encodeURIComponent(q)}`),
      ]);
      setWarehouses(wRes.items || []);
      setBins(bRes.items || []);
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
            tab === 'warehouses'
              ? exportCurrentTable(
                  'xlsx',
                  'Danh sach Kho hang',
                  ['Mã Kho', 'Tên kho', 'Loại', 'Tỉnh/TP', 'Trưởng kho', 'Số kệ Bin', 'Số SKU', 'Tổng tồn', 'Giá trị vốn'],
                  warehouses.map((w) => [w.code, w.name, w.warehouseType, w.province || '', w.managerName || '', w.binCount, w.skuCount, w.totalUnits, w.stockCostValue])
                )
              : exportCurrentTable(
                  'xlsx',
                  'Danh sach Ke Bin',
                  ['Kho', 'Phân khu', 'Mã kệ Bin', 'Loại Bin', 'Tải tối đa (kg)', 'Lấp đầy (%)', 'Hazmat', 'Khóa'],
                  bins.map((b) => [b.warehouseCode, b.zoneCode, b.binCode, b.binType, b.maxWeightKg, b.occupancyPct, b.allowHazmat ? 'Có' : 'Không', b.isLocked ? 'Khóa' : 'Mở'])
                )
          }
        >
          Xuất Excel bảng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            tab === 'warehouses'
              ? exportCurrentTable(
                  'pdf',
                  'DANH SACH KHO HANG PHU TUNG',
                  ['Mã Kho', 'Tên kho', 'Loại', 'Tỉnh/TP', 'Trưởng kho', 'Số Bin', 'Tổng tồn'],
                  warehouses.map((w) => [w.code, w.name, w.warehouseType, w.province || '', w.managerName || '', w.binCount, w.totalUnits])
                )
              : exportCurrentTable(
                  'pdf',
                  'SO DO KE BIN KHO PHU TUNG',
                  ['Kho', 'Phân khu', 'Mã Bin', 'Loại', 'Tải (kg)', 'Lấp đầy %', 'Trạng thái'],
                  bins.map((b) => [b.warehouseCode, b.zoneCode, b.binCode, b.binType, b.maxWeightKg, b.occupancyPct + '%', b.isLocked ? 'Đang khóa' : 'Sẵn sàng'])
                )
          }
        >
          In PDF bảng
        </button>
        <button
          type="button"
          className="btn sm"
          onClick={() =>
            tab === 'warehouses'
              ? setWhModal({ code: '', name: '', warehouseType: 'Branch', address: '', province: '', managerName: '', phone: '', isDefault: false, isActive: true })
              : setBinModal({ warehouseCode: warehouses[0]?.code || 'KHO-PT01', zoneCode: 'A-Nhanh', binCode: '', binType: 'Pick', maxWeightKg: 500, occupancyPct: 20, allowHazmat: false, isLocked: false, notes: '' })
          }
        >
          {tab === 'warehouses' ? '+ Thêm Kho mới' : '+ Thêm Kệ Bin mới'}
        </button>
      </>
    );
  }, [tab, warehouses, bins]);

  const whPag = usePagination(warehouses, 15);
  const binPag = usePagination(bins, 15);

  async function saveWarehouse(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/warehouses', { method: 'POST', body: whModal });
      setWhModal(null);
      flash(true, 'Đã lưu thông tin kho hàng.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function deleteWarehouse(w) {
    if (!window.confirm(`Xóa kho ${w.code} (${w.name})?`)) return;
    try {
      await api(`/api/v1/master/warehouses/${w.id}`, { method: 'DELETE' });
      flash(true, `Đã xóa kho ${w.code}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function saveBin(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/bins', {
        method: 'POST',
        body: { ...binModal, maxWeightKg: Number(binModal.maxWeightKg || 500), occupancyPct: Number(binModal.occupancyPct || 0) },
      });
      setBinModal(null);
      flash(true, 'Đã lưu thông tin kệ Bin.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function deleteBin(b) {
    if (!window.confirm(`Xóa kệ Bin ${b.binCode}?`)) return;
    try {
      await api(`/api/v1/master/bins/${b.id}`, { method: 'DELETE' });
      flash(true, `Đã xóa kệ ${b.binCode}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="row" style={{ marginBottom: 12 }}>
        <button type="button" className={`btn sm ${tab === 'warehouses' ? '' : 'ghost'}`} onClick={() => setTab('warehouses')}>
          Danh sách Kho hàng ({warehouses.length})
        </button>
        <button type="button" className={`btn sm ${tab === 'bins' ? '' : 'ghost'}`} onClick={() => setTab('bins')}>
          Sơ đồ Kệ Bin ({bins.length})
        </button>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Mã kho, tên kho, mã Bin, phân khu..." />
        </div>
        {tab === 'bins' && (
          <div className="f-item" style={{ maxWidth: 200 }}>
            <label>Lọc theo Kho</label>
            <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
              <option value="">Tất cả kho</option>
              {warehouses.map((w) => (
                <option key={w.code} value={w.code}>
                  {w.code}
                </option>
              ))}
            </select>
          </div>
        )}
        <button type="button" className="btn sm" onClick={load}>
          Tìm / Lọc
        </button>
      </div>

      {tab === 'warehouses' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã Kho</th>
                  <th>Tên Kho &amp; Địa chỉ</th>
                  <th>Loại</th>
                  <th>Quản lý / SĐT</th>
                  <th className="right">Số Bin</th>
                  <th className="right">SKU / Tồn</th>
                  <th className="right">Giá trị vốn</th>
                  <th>Trạng thái</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {whPag.paged.map((w) => (
                  <tr key={w.id} {...rd(w)}>
                    <td className="mono">
                      <b>{w.code}</b>
                      {w.isDefault && <div className="badge primary">Mặc định</div>}
                    </td>
                    <td>
                      <b>{w.name}</b>
                      <div className="muted">
                        {w.address || '—'} · {w.province || ''}
                      </div>
                    </td>
                    <td>
                      <span className="badge info">{w.warehouseType}</span>
                    </td>
                    <td>
                      {w.managerName || '—'}
                      <div className="muted mono">{w.phone || ''}</div>
                    </td>
                    <td className="right tnum">{w.binCount}</td>
                    <td className="right tnum">
                      {w.skuCount} SKU / <b>{w.totalUnits}</b>
                    </td>
                    <td className="right tnum">{fmtMoney(w.stockCostValue)}</td>
                    <td>{w.isActive ? <span className="badge success">Hoạt động</span> : <span className="badge danger">Ngưng</span>}</td>
                    <td className="right">
                      <div className="row" style={{ justifyContent: 'flex-end' }}>
                        <button type="button" className="btn xs ghost" onClick={() => setWhModal({ ...w })}>
                          Sửa
                        </button>
                        <button type="button" className="btn xs danger" onClick={() => deleteWarehouse(w)}>
                          Xóa
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...whPag} onPageChange={whPag.setPage} onPageSizeChange={whPag.setPageSize} />
        </div>
      ) : (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Kho</th>
                  <th>Phân khu (Zone)</th>
                  <th>Mã Kệ Bin</th>
                  <th>Loại Bin</th>
                  <th className="right">Tải tối đa</th>
                  <th className="right">Lấp đầy</th>
                  <th className="right">SKU / Tồn</th>
                  <th>An toàn / Trạng thái</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {binPag.paged.map((b) => (
                  <tr key={b.id} {...rd(b)}>
                    <td className="mono">
                      <b>{b.warehouseCode}</b>
                    </td>
                    <td>{b.zoneCode}</td>
                    <td className="mono">
                      <b>{b.binCode}</b>
                    </td>
                    <td>
                      <span className="badge info">{b.binType}</span>
                    </td>
                    <td className="right tnum">{b.maxWeightKg} kg</td>
                    <td className="right tnum">{b.occupancyPct}%</td>
                    <td className="right tnum">
                      {b.skuCount} / <b>{b.totalUnits}</b>
                    </td>
                    <td>
                      {b.allowHazmat && <span className="badge warning" style={{ marginRight: 4 }}>Hazmat</span>}
                      {b.isLocked ? <span className="badge danger">Khóa kiểm kê</span> : <span className="badge success">Sẵn sàng</span>}
                    </td>
                    <td className="right">
                      <div className="row" style={{ justifyContent: 'flex-end' }}>
                        <button type="button" className="btn xs ghost" onClick={() => setBinModal({ ...b })}>
                          Sửa
                        </button>
                        <button type="button" className="btn xs danger" onClick={() => deleteBin(b)}>
                          Xóa
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <PaginationBar {...binPag} onPageChange={binPag.setPage} onPageSizeChange={binPag.setPageSize} />
        </div>
      )}

      {whModal && (
        <Modal
          title="Thông tin Kho hàng"
          onClose={() => setWhModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setWhModal(null)}>
                Hủy
              </button>
              <button type="submit" form="whForm" className="btn sm">
                Lưu Kho
              </button>
            </>
          }
        >
          <form id="whForm" onSubmit={saveWarehouse}>
            <div className="form-grid">
              <div>
                <label>Mã Kho *</label>
                <input value={whModal.code} onChange={(e) => setWhModal({ ...whModal, code: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Tên Kho *</label>
                <input value={whModal.name} onChange={(e) => setWhModal({ ...whModal, name: e.target.value })} required />
              </div>
              <div>
                <label>Loại Kho</label>
                <select value={whModal.warehouseType} onChange={(e) => setWhModal({ ...whModal, warehouseType: e.target.value })}>
                  <option value="Hub">Hub (Trung tâm)</option>
                  <option value="Branch">Branch (Chi nhánh)</option>
                  <option value="Workshop">Workshop (Xưởng)</option>
                  <option value="Quarantine">Quarantine (Cách ly)</option>
                </select>
              </div>
              <div>
                <label>Tỉnh / Thành phố</label>
                <input value={whModal.province || ''} onChange={(e) => setWhModal({ ...whModal, province: e.target.value })} />
              </div>
              <div>
                <label>Địa chỉ</label>
                <input value={whModal.address || ''} onChange={(e) => setWhModal({ ...whModal, address: e.target.value })} />
              </div>
              <div>
                <label>Trưởng kho</label>
                <input value={whModal.managerName || ''} onChange={(e) => setWhModal({ ...whModal, managerName: e.target.value })} />
              </div>
              <div>
                <label>Số điện thoại</label>
                <input value={whModal.phone || ''} onChange={(e) => setWhModal({ ...whModal, phone: e.target.value })} />
              </div>
            </div>
            <div className="row" style={{ marginTop: 12 }}>
              <label className="row">
                <input type="checkbox" checked={whModal.isDefault} onChange={(e) => setWhModal({ ...whModal, isDefault: e.target.checked })} />
                <span>Kho mặc định</span>
              </label>
              <label className="row">
                <input type="checkbox" checked={whModal.isActive} onChange={(e) => setWhModal({ ...whModal, isActive: e.target.checked })} />
                <span>Đang hoạt động</span>
              </label>
            </div>
          </form>
        </Modal>
      )}

      {binModal && (
        <Modal
          title="Thông tin Kệ Bin"
          onClose={() => setBinModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setBinModal(null)}>
                Hủy
              </button>
              <button type="submit" form="binForm" className="btn sm">
                Lưu Kệ Bin
              </button>
            </>
          }
        >
          <form id="binForm" onSubmit={saveBin}>
            <div className="form-grid">
              <div>
                <label>Kho hàng *</label>
                <select value={binModal.warehouseCode || ''} onChange={(e) => setBinModal({ ...binModal, warehouseCode: e.target.value })}>
                  <option value="">-- Chọn kho hàng --</option>
                  {warehouses.map((w) => (
                    <option key={w.code} value={w.code}>
                      {w.code}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Phân khu (Zone)</label>
                <input value={binModal.zoneCode} onChange={(e) => setBinModal({ ...binModal, zoneCode: e.target.value })} required />
              </div>
              <div>
                <label>Mã Kệ Bin *</label>
                <input value={binModal.binCode} onChange={(e) => setBinModal({ ...binModal, binCode: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Loại Bin</label>
                <select value={binModal.binType} onChange={(e) => setBinModal({ ...binModal, binType: e.target.value })}>
                  <option value="Pick">Pick (Lấy lẻ)</option>
                  <option value="Bulk">Bulk (Lưu pallet)</option>
                  <option value="Receiving">Receiving (Nhận hàng)</option>
                  <option value="Quarantine">Quarantine (Cách ly)</option>
                  <option value="Core">Core (Thu hồi xác cũ)</option>
                </select>
              </div>
              <div>
                <label>Tải trọng tối đa (kg)</label>
                <input type="number" value={binModal.maxWeightKg} onChange={(e) => setBinModal({ ...binModal, maxWeightKg: e.target.value })} />
              </div>
              <div>
                <label>Tỷ lệ lấp đầy (%)</label>
                <input type="number" min="0" max="100" value={binModal.occupancyPct} onChange={(e) => setBinModal({ ...binModal, occupancyPct: e.target.value })} />
              </div>
            </div>
            <div className="row" style={{ marginTop: 12 }}>
              <label className="row">
                <input type="checkbox" checked={binModal.allowHazmat} onChange={(e) => setBinModal({ ...binModal, allowHazmat: e.target.checked })} />
                <span>Cho phép Hóa chất / Pin LFP</span>
              </label>
              <label className="row">
                <input type="checkbox" checked={binModal.isLocked} onChange={(e) => setBinModal({ ...binModal, isLocked: e.target.checked })} />
                <span>Khóa Bin (Đang kiểm kê)</span>
              </label>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 2. NHÀ CUNG CẤP & OEM =====
export function SuppliersMasterPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [q, setQ] = useState('');
  const [modal, setModal] = useState(null);

  async function load() {
    try {
      const res = await api(`/api/v1/master/suppliers?q=${encodeURIComponent(q)}`);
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
              'Nha cung cap OEM',
              ['Mã NCC', 'Tên NCC', 'MST', 'Loại', 'Liên hệ', 'SĐT', 'Lead Time (ngày)', 'Công nợ (ngày)', 'OTIF %', 'Số PO', 'Tổng giá trị'],
              items.map((s) => [s.code, s.name, s.taxCode || '', s.supplierType, s.contactName || '', s.phone || '', s.leadTimeDays, s.paymentTermDays, s.onTimeRate, s.poCount, s.totalSpend])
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
              'DANH SACH NHA CUNG CAP PHU TUNG',
              ['Mã NCC', 'Tên NCC', 'Loại', 'Liên hệ', 'LeadTime', 'OTIF %', 'Trạng thái'],
              items.map((s) => [s.code, s.name, s.supplierType, s.phone || '', `${s.leadTimeDays}d`, `${s.onTimeRate}%`, s.status])
            )
          }
        >
          In PDF bảng
        </button>
        <button
          type="button"
          className="btn sm"
          onClick={() =>
            setModal({ code: '', name: '', taxCode: '', supplierType: 'OEM', contactName: '', phone: '', email: '', address: '', paymentTermDays: 30, leadTimeDays: 5, ratingScore: 4.6, onTimeRate: 95, status: 'Active' })
          }
        >
          + Thêm Nhà cung cấp
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function save(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/suppliers', {
        method: 'POST',
        body: {
          ...modal,
          paymentTermDays: Number(modal.paymentTermDays || 30),
          leadTimeDays: Number(modal.leadTimeDays || 5),
          ratingScore: Number(modal.ratingScore || 4.5),
          onTimeRate: Number(modal.onTimeRate || 95),
        },
      });
      setModal(null);
      flash(true, 'Đã lưu thông tin nhà cung cấp.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function del(s) {
    if (!window.confirm(`Xóa nhà cung cấp ${s.code}?`)) return;
    try {
      await api(`/api/v1/master/suppliers/${s.id}`, { method: 'DELETE' });
      flash(true, `Đã xóa ${s.code}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm mã NCC / Tên / Mã số thuế</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: NCC-MOBIS, Shell..." />
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Tìm kiếm
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã NCC</th>
                <th>Tên Nhà cung cấp &amp; MST</th>
                <th>Loại</th>
                <th>Liên hệ</th>
                <th className="right">Lead-Time</th>
                <th className="right">OTIF % / Điểm</th>
                <th className="right">Số PO / Tổng mua</th>
                <th>Trạng thái</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((s) => (
                <tr key={s.id} {...rd(s, () => setModal({ ...s }))}>
                  <td className="mono">
                    <b>{s.code}</b>
                  </td>
                  <td>
                    <b>{s.name}</b>
                    <div className="muted mono">MST: {s.taxCode || '—'}</div>
                  </td>
                  <td>
                    <span className="badge primary">{s.supplierType}</span>
                  </td>
                  <td>
                    {s.contactName || '—'}
                    <div className="muted mono">{s.phone || s.email || ''}</div>
                  </td>
                  <td className="right tnum">
                    {s.leadTimeDays} ngày <span className="muted">({s.paymentTermDays}d nợ)</span>
                  </td>
                  <td className="right tnum">
                    <b>{s.onTimeRate}%</b> · ★{s.ratingScore}
                  </td>
                  <td className="right tnum">
                    {s.poCount} PO / <b>{fmtMoney(s.totalSpend)}</b>
                  </td>
                  <td>
                    <StatusBadge status={s.status} />
                  </td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button type="button" className="btn xs ghost" onClick={() => setModal({ ...s })}>
                        Sửa
                      </button>
                      <button type="button" className="btn xs danger" onClick={() => del(s)}>
                        Xóa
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

      {modal && (
        <Modal
          title="Thông tin Nhà cung cấp / Hãng OEM"
          onClose={() => setModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setModal(null)}>
                Hủy
              </button>
              <button type="submit" form="supForm" className="btn sm">
                Lưu NCC
              </button>
            </>
          }
        >
          <form id="supForm" onSubmit={save}>
            <div className="form-grid">
              <div>
                <label>Mã NCC *</label>
                <input value={modal.code} onChange={(e) => setModal({ ...modal, code: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Tên Nhà cung cấp *</label>
                <input value={modal.name} onChange={(e) => setModal({ ...modal, name: e.target.value })} required />
              </div>
              <div>
                <label>Mã số thuế</label>
                <input value={modal.taxCode || ''} onChange={(e) => setModal({ ...modal, taxCode: e.target.value })} />
              </div>
              <div>
                <label>Phân loại</label>
                <select value={modal.supplierType} onChange={(e) => setModal({ ...modal, supplierType: e.target.value })}>
                  <option value="OEM">OEM (Chính hãng)</option>
                  <option value="OES">OES</option>
                  <option value="Aftermarket">Aftermarket</option>
                  <option value="Lubricant">Dầu nhớt / Hóa chất</option>
                </select>
              </div>
              <div>
                <label>Người liên hệ</label>
                <input value={modal.contactName || ''} onChange={(e) => setModal({ ...modal, contactName: e.target.value })} />
              </div>
              <div>
                <label>Điện thoại</label>
                <input value={modal.phone || ''} onChange={(e) => setModal({ ...modal, phone: e.target.value })} />
              </div>
              <div>
                <label>Email</label>
                <input value={modal.email || ''} onChange={(e) => setModal({ ...modal, email: e.target.value })} />
              </div>
              <div>
                <label>Lead-Time giao hàng (ngày)</label>
                <input type="number" value={modal.leadTimeDays} onChange={(e) => setModal({ ...modal, leadTimeDays: e.target.value })} />
              </div>
              <div>
                <label>Hạn thanh toán (ngày)</label>
                <input type="number" value={modal.paymentTermDays} onChange={(e) => setModal({ ...modal, paymentTermDays: e.target.value })} />
              </div>
              <div>
                <label>Tỷ lệ giao đúng hạn (%)</label>
                <input type="number" step="0.1" value={modal.onTimeRate} onChange={(e) => setModal({ ...modal, onTimeRate: e.target.value })} />
              </div>
              <div>
                <label>Trạng thái</label>
                <select value={modal.status} onChange={(e) => setModal({ ...modal, status: e.target.value })}>
                  <option value="Active">Hoạt động</option>
                  <option value="Suspended">Tạm ngưng</option>
                </select>
              </div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 3. ĐẠI LÝ B2B & TÍN DỤNG =====
export function DealersMasterPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [q, setQ] = useState('');
  const [modal, setModal] = useState(null);

  async function load() {
    try {
      const res = await api(`/api/v1/master/dealers?q=${encodeURIComponent(q)}`);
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
              'Dai ly B2B',
              ['Mã ĐL', 'Tên đại lý', 'Hạng', 'Liên hệ', 'Hạn mức tín dụng', 'Nợ hiện tại', 'Khả dụng', 'Trạng thái'],
              items.map((d) => [d.dealerCode, d.name, d.dealerTier, d.phone || '', d.creditLimit, d.currentDebt, d.availableCredit, d.creditStatus])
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
              'DANH SACH DAI LY B2B & TIN DUNG',
              ['Mã ĐL', 'Tên đại lý', 'Hạng', 'Hạn mức', 'Công nợ', 'Trạng thái'],
              items.map((d) => [d.dealerCode, d.name, d.dealerTier, fmtMoney(d.creditLimit), fmtMoney(d.currentDebt), d.creditStatus])
            )
          }
        >
          In PDF bảng
        </button>
        <button
          type="button"
          className="btn sm"
          onClick={() =>
            setModal({ dealerCode: '', name: '', taxCode: '', dealerTier: 'Tier1_3S', contactName: '', phone: '', email: '', address: '', creditLimit: 500000000, currentDebt: 0, maxOverdueDays: 30, creditStatus: 'Normal' })
          }
        >
          + Thêm Đại lý B2B
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function save(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/dealers', {
        method: 'POST',
        body: {
          ...modal,
          creditLimit: Number(modal.creditLimit || 0),
          currentDebt: Number(modal.currentDebt || 0),
          maxOverdueDays: Number(modal.maxOverdueDays || 30),
        },
      });
      setModal(null);
      flash(true, 'Đã lưu thông tin đại lý.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function del(d) {
    if (!window.confirm(`Xóa đại lý ${d.dealerCode}?`)) return;
    try {
      await api(`/api/v1/master/dealers/${d.id}`, { method: 'DELETE' });
      flash(true, `Đã xóa đại lý ${d.dealerCode}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm mã Đại lý / Tên</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: VN001, Hà Nội..." />
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Tìm kiếm
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã ĐL</th>
                <th>Tên Đại lý &amp; Địa chỉ</th>
                <th>Hạng</th>
                <th>Liên hệ</th>
                <th className="right">Hạn mức tín dụng</th>
                <th className="right">Nợ hiện tại</th>
                <th className="right">Còn được mua</th>
                <th>Tín dụng</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((d) => (
                <tr key={d.id} {...rd(d, () => setModal({ ...d }))}>
                  <td className="mono">
                    <b>{d.dealerCode}</b>
                  </td>
                  <td>
                    <b>{d.name}</b>
                    <div className="muted">{d.address || '—'}</div>
                  </td>
                  <td>
                    <span className="badge info">{d.dealerTier}</span>
                  </td>
                  <td>
                    {d.contactName || '—'}
                    <div className="muted mono">{d.phone || ''}</div>
                  </td>
                  <td className="right tnum">{fmtMoney(d.creditLimit)}</td>
                  <td className="right tnum">
                    <b>{fmtMoney(d.currentDebt)}</b>
                  </td>
                  <td className="right tnum" style={{ color: 'var(--ok)' }}>
                    {fmtMoney(d.availableCredit)}
                  </td>
                  <td>
                    <StatusBadge status={d.creditStatus} />
                  </td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button type="button" className="btn xs ghost" onClick={() => setModal({ ...d })}>
                        Sửa
                      </button>
                      <button type="button" className="btn xs danger" onClick={() => del(d)}>
                        Xóa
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

      {modal && (
        <Modal
          title="Thông tin Đại lý B2B & Hạn mức Công nợ"
          onClose={() => setModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setModal(null)}>
                Hủy
              </button>
              <button type="submit" form="dlForm" className="btn sm">
                Lưu Đại lý
              </button>
            </>
          }
        >
          <form id="dlForm" onSubmit={save}>
            <div className="form-grid">
              <div>
                <label>Mã Đại lý *</label>
                <input value={modal.dealerCode} onChange={(e) => setModal({ ...modal, dealerCode: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Tên Đại lý *</label>
                <input value={modal.name} onChange={(e) => setModal({ ...modal, name: e.target.value })} required />
              </div>
              <div>
                <label>Hạng đại lý</label>
                <select value={modal.dealerTier} onChange={(e) => setModal({ ...modal, dealerTier: e.target.value })}>
                  <option value="Tier1_3S">Tier1_3S (Đại lý 3S)</option>
                  <option value="Tier2_Garage">Tier2_Garage (Gara đối tác)</option>
                  <option value="Fleet_B2B">Fleet_B2B (Đội xe)</option>
                </select>
              </div>
              <div>
                <label>Mã số thuế</label>
                <input value={modal.taxCode || ''} onChange={(e) => setModal({ ...modal, taxCode: e.target.value })} />
              </div>
              <div>
                <label>Người liên hệ</label>
                <input value={modal.contactName || ''} onChange={(e) => setModal({ ...modal, contactName: e.target.value })} />
              </div>
              <div>
                <label>SĐT</label>
                <input value={modal.phone || ''} onChange={(e) => setModal({ ...modal, phone: e.target.value })} />
              </div>
              <div>
                <label>Hạn mức tín dụng (đ)</label>
                <input type="number" value={modal.creditLimit} onChange={(e) => setModal({ ...modal, creditLimit: e.target.value })} />
              </div>
              <div>
                <label>Công nợ hiện tại (đ)</label>
                <input type="number" value={modal.currentDebt} onChange={(e) => setModal({ ...modal, currentDebt: e.target.value })} />
              </div>
              <div>
                <label>Trạng thái tín dụng</label>
                <select value={modal.creditStatus} onChange={(e) => setModal({ ...modal, creditStatus: e.target.value })}>
                  <option value="Normal">Bình thường</option>
                  <option value="Warning">Cảnh báo công nợ</option>
                  <option value="Blocked">Khóa tín dụng</option>
                </select>
              </div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}

// ===== 4. NHÓM PHỤ TÙNG & VAT =====
export function CategoriesMasterPage({ setSubbarActions, flash }) {
  const [items, setItems] = useState([]);
  const [q, setQ] = useState('');
  const [modal, setModal] = useState(null);

  async function load() {
    try {
      const res = await api(`/api/v1/master/categories?q=${encodeURIComponent(q)}`);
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
              'Nhom phu tung',
              ['Mã nhóm', 'Tên nhóm', 'VAT mặc định (%)', 'MinStock mặc định', 'Chính sách ABC', 'Số SKU', 'Tổng tồn'],
              items.map((c) => [c.code, c.name, c.defaultVatRate, c.defaultMinStock, c.abcPolicy, c.skuCount, c.totalUnits])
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
              'DANH MUC NHOM PHU TUNG',
              ['Mã nhóm', 'Tên nhóm', 'VAT %', 'ABC', 'Số SKU', 'Tổng tồn'],
              items.map((c) => [c.code, c.name, c.defaultVatRate + '%', c.abcPolicy, c.skuCount, c.totalUnits])
            )
          }
        >
          In PDF bảng
        </button>
        <button
          type="button"
          className="btn sm"
          onClick={() => setModal({ code: '', name: '', description: '', defaultVatRate: 8, defaultMinStock: 10, abcPolicy: 'B', isActive: true })}
        >
          + Thêm Nhóm phụ tùng
        </button>
      </>
    );
  }, [items]);

  const pag = usePagination(items, 15);

  async function save(e) {
    e.preventDefault();
    try {
      await api('/api/v1/master/categories', {
        method: 'POST',
        body: { ...modal, defaultVatRate: Number(modal.defaultVatRate || 8), defaultMinStock: Number(modal.defaultMinStock || 10) },
      });
      setModal(null);
      flash(true, 'Đã lưu nhóm phụ tùng.');
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  async function del(c) {
    if (!window.confirm(`Xóa nhóm ${c.code}?`)) return;
    try {
      await api(`/api/v1/master/categories/${c.id}`, { method: 'DELETE' });
      flash(true, `Đã xóa nhóm ${c.code}.`);
      load();
    } catch (err) {
      if (err.message !== 'AUTH_REQUIRED') flash(false, err.message);
    }
  }

  return (
    <>
      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm mã hoặc tên nhóm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="VD: Lọc, Phanh, Pin..." />
        </div>
        <button type="button" className="btn sm" onClick={load}>
          Tìm kiếm
        </button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã Nhóm</th>
                <th>Tên Nhóm &amp; Mô tả</th>
                <th className="right">VAT mặc định</th>
                <th className="right">MinStock mặc định</th>
                <th>Chính sách ABC</th>
                <th className="right">SKU / Tổng tồn</th>
                <th>Trạng thái</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((c) => (
                <tr key={c.id} {...rd(c, () => setModal({ ...c }))}>
                  <td className="mono">
                    <b>{c.code}</b>
                  </td>
                  <td>
                    <b>{c.name}</b>
                    <div className="muted">{c.description || '—'}</div>
                  </td>
                  <td className="right tnum">{c.defaultVatRate}%</td>
                  <td className="right tnum">{c.defaultMinStock}</td>
                  <td>
                    <span className="badge primary">Nhóm {c.abcPolicy}</span>
                  </td>
                  <td className="right tnum">
                    {c.skuCount} SKU / <b>{c.totalUnits}</b>
                  </td>
                  <td>{c.isActive ? <span className="badge success">Hoạt động</span> : <span className="badge danger">Ẩn</span>}</td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end' }}>
                      <button type="button" className="btn xs ghost" onClick={() => setModal({ ...c })}>
                        Sửa
                      </button>
                      <button type="button" className="btn xs danger" onClick={() => del(c)}>
                        Xóa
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

      {modal && (
        <Modal
          title="Thông tin Nhóm phụ tùng"
          onClose={() => setModal(null)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setModal(null)}>
                Hủy
              </button>
              <button type="submit" form="catForm" className="btn sm">
                Lưu Nhóm
              </button>
            </>
          }
        >
          <form id="catForm" onSubmit={save}>
            <div className="form-grid">
              <div>
                <label>Mã Nhóm *</label>
                <input value={modal.code} onChange={(e) => setModal({ ...modal, code: e.target.value.toUpperCase() })} required />
              </div>
              <div>
                <label>Tên Nhóm *</label>
                <input value={modal.name} onChange={(e) => setModal({ ...modal, name: e.target.value })} required />
              </div>
              <div>
                <label>VAT mặc định (%)</label>
                <select value={modal.defaultVatRate} onChange={(e) => setModal({ ...modal, defaultVatRate: Number(e.target.value) })}>
                  <option value={8}>8%</option>
                  <option value={10}>10%</option>
                </select>
              </div>
              <div>
                <label>MinStock mặc định</label>
                <input type="number" value={modal.defaultMinStock} onChange={(e) => setModal({ ...modal, defaultMinStock: e.target.value })} />
              </div>
              <div>
                <label>Chính sách ABC</label>
                <select value={modal.abcPolicy} onChange={(e) => setModal({ ...modal, abcPolicy: e.target.value })}>
                  <option value="A">A</option>
                  <option value="B">B</option>
                  <option value="C">C</option>
                </select>
              </div>
              <div>
                <label>Mô tả</label>
                <input value={modal.description || ''} onChange={(e) => setModal({ ...modal, description: e.target.value })} />
              </div>
            </div>
          </form>
        </Modal>
      )}
    </>
  );
}
