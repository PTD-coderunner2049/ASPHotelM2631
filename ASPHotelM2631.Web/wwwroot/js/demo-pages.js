(() => {
    const page = document.querySelector('[data-demo-page]');
    if (!page) return;
    const key = 'aurora.ui-demo.v1';
    const initial = {
        bookings: [
            { code:'AU-2501', guest:'Nguyễn Minh Anh', room:'201', type:'Deluxe King', from:'2026-12-22', to:'2026-12-24', status:'Chờ thanh toán', total:2900000 },
            { code:'AU-2502', guest:'Trần Gia Hân', room:'305', type:'Deluxe Twin', from:'2026-12-20', to:'2026-12-23', status:'Đã xác nhận', total:4950000 },
            { code:'AU-2503', guest:'Lê Thanh Bình', room:'402', type:'Executive Suite', from:'2026-12-19', to:'2026-12-21', status:'Đang lưu trú', total:5600000 }
        ],
        rooms: [
            {number:'101', type:'Standard', status:'Trống sạch'}, {number:'102', type:'Standard', status:'Cần dọn'},
            {number:'201', type:'Deluxe King', status:'Trống sạch'}, {number:'202', type:'Deluxe King', status:'Bảo trì'},
            {number:'305', type:'Deluxe Twin', status:'Trống sạch'}, {number:'402', type:'Executive Suite', status:'Đang ở'}
        ],
        incidents: [{id:1, room:'202', text:'Điều hòa cần kiểm tra', status:'Đang xử lý'}]
    };
    let state;
    try { state = JSON.parse(sessionStorage.getItem(key)) || structuredClone(initial); }
    catch { state = structuredClone(initial); }
    const save = () => sessionStorage.setItem(key, JSON.stringify(state));
    const make = (tag, text, className) => { const node = document.createElement(tag); if (text !== undefined && text !== null) node.textContent = String(text); if (className) node.className = className; return node; };
    const button = (label, action, style = 'secondary') => { const node = make('button', label, `demo-button ${style}`); node.type = 'button'; node.addEventListener('click', action); return node; };
    const message = text => { const node = page.querySelector('[data-message]'); if (node) { node.textContent = text; node.hidden = false; } };
    const money = value => new Intl.NumberFormat('vi-VN', {style:'currency', currency:'VND'}).format(value);
    const date = value => { const [year, month, day] = value.split('-'); return `${day}/${month}/${year}`; };
    const badge = status => make('span', status, `demo-badge ${status === 'Đã hủy' || status === 'Bảo trì' ? 'muted' : status === 'Chờ thanh toán' || status === 'Cần dọn' ? 'warning' : 'success'}`);
    const line = (label, value) => { const node = make('div', null, 'demo-detail'); node.append(make('span', label), make('strong', value)); return node; };
    function bookingCard(item) {
        const card = make('article', null, 'demo-card');
        const header = make('div', null, 'demo-card-top'), title = make('div');
        title.append(make('h3', `${item.type} · Phòng ${item.room}`), make('p', `Mã ${item.code} · ${item.guest}`)); header.append(title, badge(item.status));
        const details = make('div', null, 'demo-details'); details.append(line('Nhận phòng', date(item.from)), line('Trả phòng', date(item.to)), line('Tổng tiền', money(item.total)));
        const actions = make('div', null, 'demo-actions'); card.append(header, details, actions); return { card, actions };
    }
    function renderBookings() {
        const list = page.querySelector('[data-list]'), filter = page.querySelector('[data-filter]').value;
        list.replaceChildren();
        const items = state.bookings.filter(item => item.guest === 'Nguyễn Minh Anh' && (filter === 'all' || item.status === filter));
        if (!items.length) list.append(make('div', 'Không có booking mẫu phù hợp.', 'demo-empty'));
        items.forEach(item => {
            const {card, actions} = bookingCard(item);
            if (item.status === 'Chờ thanh toán') actions.append(button('Thanh toán Stripe (demo)', () => {
                if (!window.confirm(`Mô phỏng thanh toán ${money(item.total)} cho ${item.code}? Không có giao dịch thật.`)) return;
                item.status = 'Đã xác nhận'; save(); renderBookings(); message('Đã mô phỏng thanh toán thành công. Không có giao dịch thật.');
            }, 'primary'));
            if (['Chờ thanh toán','Đã xác nhận'].includes(item.status)) actions.append(button('Hủy booking', () => {
                if (!window.confirm(`Hủy booking mẫu ${item.code}?`)) return;
                item.status = 'Đã hủy'; save(); renderBookings(); message(`Đã hủy booking mẫu ${item.code}.`);
            }, 'danger'));
            list.append(card);
        });
    }
    function renderOperations() {
        const list = page.querySelector('[data-list]'), query = page.querySelector('[data-search]').value.trim().toLocaleLowerCase('vi'); list.replaceChildren();
        const items = state.bookings.filter(item => `${item.code} ${item.guest}`.toLocaleLowerCase('vi').includes(query));
        if (!items.length) list.append(make('div', 'Không tìm thấy booking mẫu.', 'demo-empty'));
        items.forEach(item => {
            const {card, actions} = bookingCard(item);
            if (item.status === 'Đã xác nhận') actions.append(button('Check-in', () => operate(item, 'checkin'), 'primary'));
            if (item.status === 'Đang lưu trú') {
                actions.append(button('Check-out', () => operate(item, 'checkout'), 'primary'));
                actions.append(button('Gia hạn', () => operate(item, 'extend')));
                actions.append(button('Đổi phòng', () => operate(item, 'change')));
            }
            if (!actions.childElementCount) actions.append(make('span', 'Không có thao tác lưu trú khả dụng.', 'demo-note'));
            list.append(card);
        });
    }
    const dialog = page.querySelector('[data-dialog]');
    page.querySelector('[data-close]')?.addEventListener('click', () => dialog.close());
    let selected, operation;
    function operate(item, action) {
        selected = item; operation = action;
        const title = {checkin:'Nhận phòng', checkout:'Trả phòng', extend:'Gia hạn lưu trú', change:'Đổi phòng'}[action];
        page.querySelector('[data-dialog-title]').textContent = title;
        page.querySelector('[data-dialog-description]').textContent = `${item.code} · ${item.guest} · Phòng ${item.room}`;
        const field = page.querySelector('[data-dialog-field]'), input = page.querySelector('[data-dialog-input]');
        const needsInput = action === 'extend' || action === 'change'; field.hidden = !needsInput; input.required = needsInput; input.value = '';
        input.type = action === 'extend' ? 'date' : 'text';
        page.querySelector('[data-dialog-label]').textContent = action === 'extend' ? 'Ngày trả phòng mới' : 'Số phòng mới (phòng trống sạch)';
        page.querySelector('[data-form-error]').hidden = true; dialog.showModal();
    }
    page.querySelector('[data-operation-form]')?.addEventListener('submit', event => {
        event.preventDefault(); const input = page.querySelector('[data-dialog-input]'), error = page.querySelector('[data-form-error]');
        if (operation === 'extend' && input.value <= selected.to) { error.textContent = 'Ngày mới phải sau ngày trả phòng hiện tại.'; error.hidden = false; return; }
        const oldRoom = state.rooms.find(room => room.number === selected.room);
        if (operation === 'change') {
            const next = state.rooms.find(room => room.number === input.value.trim());
            if (!next || next.status !== 'Trống sạch' || next.type !== selected.type) { error.textContent = 'Chọn phòng trống sạch cùng hạng trong sơ đồ phòng.'; error.hidden = false; return; }
            if (oldRoom) oldRoom.status = 'Cần dọn'; next.status = 'Đang ở'; selected.room = next.number;
        }
        if (operation === 'checkin') {
            if (!oldRoom || oldRoom.status !== 'Trống sạch') { error.textContent = 'Phòng phải trống sạch trước khi nhận khách.'; error.hidden = false; return; }
            selected.status = 'Đang lưu trú'; oldRoom.status = 'Đang ở';
        }
        if (operation === 'checkout') { selected.status = 'Đã trả phòng'; if (oldRoom) oldRoom.status = 'Cần dọn'; }
        if (operation === 'extend') {
            const oldNights = Math.max(1, Math.round((Date.parse(selected.to) - Date.parse(selected.from)) / 86400000));
            const newNights = Math.round((Date.parse(input.value) - Date.parse(selected.from)) / 86400000);
            selected.total = Math.round(selected.total / oldNights * newNights);
            selected.to = input.value;
        }
        save(); dialog.close(); renderOperations(); message(`Đã thực hiện thao tác mô phỏng cho ${selected.code}.`);
    });
    function renderRooms() {
        const list = page.querySelector('[data-list]'), filter = page.querySelector('[data-filter]').value; list.replaceChildren();
        const items = state.rooms.filter(room => filter === 'all' || room.status === filter);
        if (!items.length) list.append(make('div', 'Không có phòng mẫu phù hợp.', 'demo-empty'));
        items.forEach(room => {
            const card = make('article', null, 'demo-room'), top = make('div', null, 'demo-card-top'); top.append(make('h3', `Phòng ${room.number}`), badge(room.status));
            const actions = make('div', null, 'demo-actions');
            if (room.status === 'Cần dọn') actions.append(button('Đã dọn sạch', () => { room.status = 'Trống sạch'; save(); renderRooms(); message(`Đã cập nhật phòng mẫu ${room.number}.`); }));
            if (room.status === 'Trống sạch') actions.append(button('Đánh dấu cần dọn', () => { room.status = 'Cần dọn'; save(); renderRooms(); message(`Đã cập nhật phòng mẫu ${room.number}.`); }));
            actions.append(button('Báo sự cố', () => { selected = room; page.querySelector('[data-room-number]').textContent = room.number; page.querySelector('[data-incident-form]').reset(); dialog.showModal(); }));
            card.append(top, make('p', room.type), actions); list.append(card);
        });
        const incidents = page.querySelector('[data-incidents]'); incidents.replaceChildren();
        if (!state.incidents.length) incidents.append(make('div', 'Chưa có sự cố mẫu.', 'demo-empty'));
        state.incidents.forEach(item => {
            const card = make('article', null, 'demo-incident'), info = make('div'); info.append(make('strong', `Phòng ${item.room} · ${item.text}`), make('p', item.status)); card.append(info);
            if (item.status !== 'Đã xử lý') card.append(button('Đánh dấu đã xử lý', () => { item.status = 'Đã xử lý'; save(); renderRooms(); message('Đã cập nhật sự cố mẫu.'); })); incidents.append(card);
        });
    }
    page.querySelector('[data-incident-form]')?.addEventListener('submit', event => {
        event.preventDefault(); const text = event.currentTarget.elements.description.value.trim(); if (!text) return;
        state.incidents.push({id:Date.now(), room:selected.number, text, status:'Đang xử lý'}); save(); dialog.close(); renderRooms(); message(`Đã ghi nhận sự cố mẫu cho phòng ${selected.number}.`);
    });
    page.querySelector('[data-permission-form]')?.addEventListener('submit', event => {
        event.preventDefault(); const form = event.currentTarget;
        const permissions = { booking:['customer'], reception:['receptionist','manager','admin'], rooms:['receptionist','housekeeping','manager','admin'], housekeeping:['housekeeping','manager','admin'], finance:['accountant','manager','admin'], permissions:['admin'] };
        const allowed = permissions[form.elements.feature.value].includes(form.elements.role.value);
        const result = page.querySelector('[data-permission-result]'); result.textContent = allowed ? 'Được phép (mô phỏng): vai trò có quyền sử dụng chức năng này.' : 'Không được phép (mô phỏng): vai trò không có quyền sử dụng chức năng này.'; result.classList.toggle('denied', !allowed);
    });
    const banner = page.querySelector('.demo-banner');
    if (banner && page.dataset.demoPage !== 'permissions') {
        const reset = button('Khôi phục dữ liệu mẫu', () => {
            if (!window.confirm('Khôi phục dữ liệu mô phỏng ban đầu trong tab này?')) return;
            state = structuredClone(initial); save();
            if (page.dataset.demoPage === 'bookings') renderBookings();
            if (page.dataset.demoPage === 'operations') renderOperations();
            if (page.dataset.demoPage === 'rooms') renderRooms();
            message('Đã khôi phục dữ liệu mô phỏng ban đầu.');
        });
        reset.classList.add('demo-reset'); banner.append(' ', reset);
    }
    if (page.dataset.demoPage === 'bookings') { page.querySelector('[data-filter]').addEventListener('change', renderBookings); renderBookings(); }
    if (page.dataset.demoPage === 'operations') { page.querySelector('[data-search]').addEventListener('input', renderOperations); renderOperations(); }
    if (page.dataset.demoPage === 'rooms') { page.querySelector('[data-filter]').addEventListener('change', renderRooms); renderRooms(); }
})();
