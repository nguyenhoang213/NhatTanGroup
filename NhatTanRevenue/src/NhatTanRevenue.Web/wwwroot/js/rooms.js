// Room presentation uses the shared mock source and filters from app.js.
const roomColors = {
    'Sẵn sàng': '#16a34a',
    'Phòng bẩn': '#facc15',
    'Đang có khách': '#dc2626',
    'Khách ra ngoài': '#9333ea',
    'Đang dọn': '#929baa',
    'Đang sửa chữa': '#414b59'
};

async function roomPage(g) {
    rooms = await api('/api/rooms');
    if (g !== generation) return;
    const selected = rooms.filter(r => data.query.hotels.includes(r.hotelId));
    const counts = [['Tổng số phòng', selected.length], ...Object.keys(roomColors).map(s => [s, selected.filter(r => r.status === s).length])];
    $('#content').innerHTML = '<div class="notice">Trạng thái phòng hiện tại · Dữ liệu mô phỏng. Mỗi hàng là một tầng, số phòng sắp xếp tăng dần. Trên màn hình nhỏ, vuốt ngang hàng phòng để xem tiếp.</div>' +
        `<div class="room-stats">${counts.map(([s, n]) => `<div class="room-stat"><span><i class="dot" style="background:${roomColors[s] || '#dc2626'}"></i>${s}</span><b>${n}</b></div>`).join('')}</div>
        <div class="toolbar">
            <label>Hiển thị <select id="room-mode"><option value="all">Sơ đồ tất cả cơ sở</option>${data.hotels.map(h => `<option value="${h.hotel.id}">${esc(h.hotel.name)}</option>`).join('')}<option value="summary">Bảng tổng hợp</option></select></label>
            <select id="room-floor" aria-label="Lọc tầng"><option value="">Tất cả tầng</option>${[...new Set(selected.map(r => r.floor))].sort((a, b) => a - b).map(f => `<option value="${f}">Tầng ${f}</option>`).join('')}</select>
            <select id="room-type" aria-label="Loại phòng"><option value="">Tất cả loại phòng</option><option>Standard</option><option>Superior</option><option>Deluxe</option></select>
            <select id="room-status" aria-label="Trạng thái phòng"><option value="">Tất cả trạng thái</option>${Object.keys(roomColors).map(s => `<option>${s}</option>`).join('')}</select>
        </div>
        <div class="room-key" aria-label="Chú thích trạng thái phòng">${Object.entries(roomColors).map(([name, color]) => `<span><i style="background:${color}"></i>${name}</span>`).join('')}</div>
        <div id="room-content"></div>`;
    if (!['all', 'summary'].includes(roomMode) && !data.hotels.some(h => h.hotel.id === roomMode)) roomMode = 'all';
    $('#room-mode').value = roomMode;
    ['room-mode', 'room-floor', 'room-type', 'room-status'].forEach(id => {
        $('#' + id).onchange = () => {
            roomMode = $('#room-mode').value;
            renderRooms(selected);
        };
    });
    renderRooms(selected);
}

function renderRooms(selected) {
    const filtered = selected.filter(r =>
        (['all', 'summary'].includes(roomMode) || r.hotelId === roomMode) &&
        (!$('#room-floor').value || r.floor === Number($('#room-floor').value)) &&
        (!$('#room-type').value || r.type === $('#room-type').value) &&
        (!$('#room-status').value || r.status === $('#room-status').value));

    if (roomMode === 'summary') {
        $('#room-content').innerHTML = panel('Tình trạng phòng theo cơ sở', 'Nhấn tên cơ sở để xem các ô phòng',
            `<div class="table-wrap"><table><thead><tr><th>Cơ sở</th><th>Tổng phòng</th>${Object.keys(roomColors).map(s => `<th>${s}</th>`).join('')}</tr></thead><tbody>${data.hotels.map(h => {
                const hotelRooms = filtered.filter(r => r.hotelId === h.hotel.id);
                return `<tr><td><button data-room-hotel="${h.hotel.id}">${esc(h.hotel.name)} →</button></td><td>${hotelRooms.length}</td>${Object.keys(roomColors).map(s => `<td>${hotelRooms.filter(r => r.status === s).length}</td>`).join('')}</tr>`;
            }).join('')}</tbody></table></div>`);
        $$('[data-room-hotel]').forEach(b => b.onclick = () => {
            roomMode = b.dataset.roomHotel;
            $('#room-mode').value = roomMode;
            renderRooms(selected);
        });
        return;
    }

    const hotels = data.hotels.filter(h => roomMode === 'all' || h.hotel.id === roomMode);
    $('#room-content').innerHTML = hotels.map(h => {
        const hotelRooms = filtered.filter(r => r.hotelId === h.hotel.id);
        const body = roomFloorMarkup(hotelRooms);
        return `<div class="hotel-room-map" data-property="${esc(h.hotel.id)}">${panel('Sơ đồ phòng · ' + esc(h.hotel.name), `${hotelRooms.length} phòng đang hiển thị · Nhấn ô phòng để xem chi tiết`, body)}</div>`;
    }).join('');

    bindRoomTiles($('#room-content'), filtered);
}

function roomFloorMarkup(hotelRooms) {
    const floors = [...new Set(hotelRooms.map(r => r.floor))].sort((a, b) => a - b);
    return floors.length ? floors.map(floor => {
        const floorRooms = hotelRooms.filter(r => r.floor === floor)
            .sort((a, b) => a.number.localeCompare(b.number, 'vi', { numeric: true }));
        return `<section class="floor-row" data-floor="${floor}" aria-label="Tầng ${floor}"><h3>Tầng ${floor}</h3>
            <div class="room-grid" tabindex="0" aria-label="Danh sách phòng tầng ${floor}">${floorRooms.map(r =>
                `<button class="room ${r.status === 'Phòng bẩn' ? 'room-dirty' : ''}" style="--status:${roomColors[r.status]}" data-room="${esc(r.number)}" data-property="${esc(r.hotelId)}" title="Phòng ${esc(r.number)} · ${esc(r.status)} · Cập nhật ${r.updatedAt.slice(11, 16)}" aria-label="Phòng ${esc(r.number)}, ${esc(r.status)}">
                    <b>${esc(r.number)}</b><span>${esc(r.status)}</span><small>${r.updatedAt.slice(11, 16)}</small>
                </button>`).join('')}</div></section>`;
    }).join('') : '<div class="empty">Không có phòng phù hợp bộ lọc.</div>';
}

function bindRoomTiles(root, filtered) {
    $$('[data-room]', root).forEach(button => button.onclick = () => {
        const room = filtered.find(r => r.hotelId === button.dataset.property && r.number === button.dataset.room);
        const hotel = data.hotels.find(h => h.hotel.id === room.hotelId);
        modal('Chi tiết phòng ' + room.number, `<div class="detail-list">${[
            ['Cơ sở', hotel?.hotel.name || room.hotelId], ['Tầng', room.floor], ['Loại phòng', room.type],
            ['Trạng thái', room.status], ['Cập nhật', display(room.updatedAt.slice(0, 10)) + ' ' + room.updatedAt.slice(11, 16)], ['Nguồn', 'Dữ liệu mô phỏng']
        ].map(([key, value]) => `<div><small>${key}</small><b>${esc(value)}</b></div>`).join('')}</div>`);
    });
}
