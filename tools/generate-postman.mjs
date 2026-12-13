import { writeFileSync, mkdirSync } from 'node:fs';

const output = new URL('../postman/', import.meta.url);
mkdirSync(output, { recursive: true });

const auth = (token) => ({
  type: 'bearer',
  bearer: [{ key: 'token', value: `{{${token}}}`, type: 'string' }]
});
const script = (...lines) => [{ listen: 'test', script: { type: 'text/javascript', exec: lines } }];
const status = (code, ...extra) => script(
  `pm.test('HTTP ${code}', () => pm.response.to.have.status(${code}));`,
  ...extra
);
const request = (name, method, path, options = {}) => {
  const item = {
    name,
    request: {
      method,
      header: options.body ? [{ key: 'Content-Type', value: 'application/json' }] : [],
      url: `{{baseUrl}}${path}`,
      auth: options.token ? auth(options.token) : { type: 'noauth' },
      ...(options.body ? { body: { mode: 'raw', raw: JSON.stringify(options.body, null, 2), options: { raw: { language: 'json' } } } } : {}),
      ...(options.description ? { description: options.description } : {})
    },
    event: status(options.expected ?? 200, ...(options.tests ?? []))
  };
  return item;
};
const folder = (name, items, description) => ({ name, description, item: items });
const login = (role, email) => request(`Đăng nhập ${role}`, 'POST', '/api/sessions', {
  body: { identifier: `{{${email}}}`, password: '{{demoPassword}}' }, expected: 201,
  tests: [
    `const result = pm.response.json();`,
    `pm.test('JWT được cấp', () => pm.expect(result.token).to.be.a('string').and.not.empty);`,
    `pm.environment.set('${role}Token', result.token);`
  ]
});

const collection = {
  info: {
    name: 'ASPHotelM2631 API - Authorization, Stays, Payment, Rooms, Bookings',
    description: 'Chạy các request đăng nhập trước. Các thư mục có chữ Manual sẽ thay đổi dữ liệu và cần chạy từng request theo hướng dẫn trong README.',
    schema: 'https://schema.getpostman.com/json/collection/v2.1.0/collection.json'
  },
  event: [{ listen: 'prerequest', script: { type: 'text/javascript', exec: [
    'const hotelDate = (days) => new Date(Date.now() + (days * 24 + 7) * 60 * 60 * 1000).toISOString().slice(0, 10);',
    "pm.environment.set('today', hotelDate(0));",
    "pm.environment.set('tomorrow', hotelDate(1));",
    "pm.environment.set('threeDaysLater', hotelDate(3));"
  ] } }],
  item: [
    folder('01 Authorization - smoke', [
      login('customer', 'customerEmail'), login('reception', 'receptionEmail'),
      login('housekeeping', 'housekeepingEmail'), login('accounting', 'accountingEmail'),
      login('manager', 'managerEmail'), login('admin', 'adminEmail'),
      request('Phiên hiện tại', 'GET', '/api/sessions/current', { token: 'customerToken', tests: ["pm.test('Đúng vai trò khách', () => pm.expect(pm.response.json().role).to.be.a('string'));" ] }),
      request('Khách được vào khu khách', 'GET', '/api/customer', { token: 'customerToken' }),
      request('Lễ tân được vào khu lễ tân', 'GET', '/api/reception', { token: 'receptionToken' }),
      request('Buồng phòng được vào khu buồng phòng', 'GET', '/api/housekeeping', { token: 'housekeepingToken' }),
      request('Kế toán được vào khu kế toán', 'GET', '/api/accounting', { token: 'accountingToken' }),
      request('Quản lý được vào khu quản lý', 'GET', '/api/manager', { token: 'managerToken' }),
      request('Admin được vào khu admin', 'GET', '/api/admin', { token: 'adminToken' }),
      request('Không đăng nhập trả 401', 'GET', '/api/sessions/current', { expected: 401 }),
      request('Khách không được vào admin trả 403', 'GET', '/api/admin', { token: 'customerToken', expected: 403 }),
      request('Sai mật khẩu trả 401', 'POST', '/api/sessions', { body: { identifier: '{{customerEmail}}', password: 'WrongPassword123!' }, expected: 401 }),
      request('Đăng ký trùng trả 409', 'POST', '/api/users', { body: { fullName: 'Khách Trùng', identifier: '{{customerEmail}}', password: '{{demoPassword}}' }, expected: 409 })
    ], 'Chạy đầu tiên để lưu token vào environment. Chỉ dùng tài khoản Development.'),

    folder('02 Rooms - smoke', [
      request('Danh sách loại phòng', 'GET', '/api/room-types', { tests: [
        "const standard = pm.response.json().find(x => x.name === 'Standard');",
        "pm.test('Có Standard', () => pm.expect(standard).to.exist);",
        "if (standard) pm.environment.set('standardRoomTypeId', standard.id);"
      ] }),
      request('Tìm phòng theo ngày và số khách', 'GET', '/api/rooms?checkIn={{tomorrow}}&checkOut={{threeDaysLater}}&guests=2&page=1&pageSize=10', { tests: [
        "pm.test('Có danh sách phòng', () => pm.expect(pm.response.json().items).to.be.an('array'));"
      ] }),
      request('Chi tiết loại phòng', 'GET', '/api/room-types/{{standardRoomTypeId}}?checkIn={{tomorrow}}&checkOut={{threeDaysLater}}&guests=2'),
      request('Bảng phòng nhân viên', 'GET', '/api/staff/rooms/board', { token: 'receptionToken', tests: [
        "const rooms = pm.response.json();",
        "pm.test('Bảng phòng có 45 phòng seed', () => pm.expect(rooms.length).to.be.at.least(45));",
        "for (const [number, key] of [['105','dirtyRoomId'], ['302','readySuiteRoomId'], ['104','readyStandardRoomId'], ['305','incidentRoomId']]) { const room = rooms.find(x => x.roomNumber === number); if (room) pm.environment.set(key, room.roomId); }"
      ] }),
      request('Chi tiết phòng', 'GET', '/api/staff/rooms/{{dirtyRoomId}}', { token: 'receptionToken' }),
      request('Danh sách phòng cần dọn', 'GET', '/api/housekeeping/rooms', { token: 'housekeepingToken' }),
      request('Sự cố chưa xử lý', 'GET', '/api/staff/incidents?openOnly=true', { token: 'receptionToken', tests: [
        "const incidents = pm.response.json();",
        "pm.test('Có sự cố mẫu', () => pm.expect(incidents.length).to.be.at.least(1));",
        "if (incidents.length) pm.environment.set('incidentId', incidents[0].id);"
      ] })
    ], 'Các request chỉ đọc; bảng phòng lưu ID phòng vào environment.'),

    folder('03 Bookings - smoke', [
      request('Booking của khách', 'GET', '/api/bookings?page=1&pageSize=20', { token: 'customerToken' }),
      request('Chi tiết booking online', 'GET', '/api/bookings/BKDEMO1234', { token: 'customerToken' }),
      request('Khách không xem booking của người khác', 'GET', '/api/bookings/BKSCN00005', { token: 'customerToken', expected: 404 }),
      request('Phòng trống cho lễ tân', 'GET', '/api/reception/rooms/availability?checkIn={{tomorrow}}&checkOut={{threeDaysLater}}', { token: 'receptionToken' }),
      request('Danh sách booking lễ tân', 'GET', '/api/reception/bookings?page=1&pageSize=20', { token: 'receptionToken', tests: [
        "const booking = pm.response.json().items.find(x => x.code === 'BKSCN00010');",
        "if (booking) pm.environment.set('counterBookingId', booking.id);"
      ] }),
      request('Danh sách khách lễ tân', 'GET', '/api/reception/guests?page=1&pageSize=20', { token: 'receptionToken', tests: [
        "const guest = pm.response.json().items.find(x => x.fullName === 'Nguyễn Thị An');",
        "if (guest) pm.environment.set('guestId', guest.id);"
      ] }),
      request('Chi tiết booking tại quầy', 'GET', '/api/reception/bookings/{{counterBookingId}}', { token: 'receptionToken' })
    ], 'Booking BKDEMO thuộc tài khoản khách thử; BKSCN dùng để xem nhiều trạng thái.'),

    folder('04 Stays - smoke', [
      request('Tìm lưu trú đang check-in', 'GET', '/api/staff/bookings?status=CheckedIn', { token: 'receptionToken' }),
      request('Chi tiết lưu trú', 'GET', '/api/staff/bookings/BKSCN00005', { token: 'receptionToken' })
    ]),

    folder('05 Payment - smoke', [
      request('Lịch sử thanh toán booking của khách', 'GET', '/api/bookings/BKDEMO1234/payments', { token: 'customerToken' }),
      request('Khách không xem thanh toán người khác', 'GET', '/api/bookings/BKSCN00005/payments', { token: 'customerToken', expected: 404 }),
      request('Stripe cancel callback', 'GET', '/api/payments/stripe/cancel')
    ], 'Không khởi tạo Checkout thật trong smoke run.'),

    folder('Manual - Rooms và sự cố', [
      request('Bắt đầu dọn phòng 105', 'PUT', '/api/housekeeping/rooms/{{dirtyRoomId}}/status', { token: 'housekeepingToken', body: { status: 'Cleaning' } }),
      request('Đánh dấu phòng 105 sẵn sàng', 'PUT', '/api/housekeeping/rooms/{{dirtyRoomId}}/status', { token: 'housekeepingToken', body: { status: 'Available' } }),
      request('Báo cáo sự cố phòng 305', 'POST', '/api/staff/rooms/{{incidentRoomId}}/incidents', { token: 'housekeepingToken', body: { description: 'Sự cố Postman cần xử lý', blocksRoom: false }, tests: ["pm.environment.set('createdIncidentId', pm.response.json().id);"] }),
      request('Lễ tân xử lý sự cố', 'POST', '/api/staff/incidents/{{createdIncidentId}}/resolve', { token: 'receptionToken', body: { resolution: 'Đã kiểm tra và xử lý' } })
    ], 'Chạy theo thứ tự khi muốn thay đổi dữ liệu; không chạy cùng smoke folders.'),

    folder('Manual - Bookings và Stays', [
      request('Tạo booking online', 'POST', '/api/bookings', { token: 'customerToken', body: { roomTypeId: '{{standardRoomTypeId}}', checkIn: '{{tomorrow}}', checkOut: '{{threeDaysLater}}', guests: 2 }, expected: 201, tests: ["pm.environment.set('createdBookingCode', pm.response.json().code);"] }),
      request('Xác nhận bằng thanh toán giả lập (Development)', 'POST', '/api/bookings/{{createdBookingCode}}/simulated-payment', { token: 'customerToken', description: 'Dùng khi chưa muốn gọi Stripe thật.' }),
      request('Hủy booking online vừa tạo', 'DELETE', '/api/bookings/{{createdBookingCode}}', { token: 'customerToken', expected: 204 }),
      request('Tạo booking tại quầy', 'POST', '/api/reception/bookings', { token: 'receptionToken', body: { guestId: '{{guestId}}', roomId: '{{readyStandardRoomId}}', checkIn: '{{tomorrow}}', checkOut: '{{threeDaysLater}}', guestCount: 2, channel: 'WalkIn' }, expected: 201, tests: ["pm.environment.set('newCounterBookingId', pm.response.json().id);"] }),
      request('Xác nhận booking tại quầy', 'POST', '/api/reception/bookings/{{newCounterBookingId}}/confirm', { token: 'receptionToken', body: { paidAmount: 0 } }),
      request('Cập nhật thông tin khách', 'PUT', '/api/staff/bookings/BKSCN00003/guest', { token: 'receptionToken', body: { fullName: 'Lê Minh Chi', phone: '0900000013', idNumber: 'DEMO123456', guestCount: 2 } }),
      request('Check-in booking đã xác nhận', 'POST', '/api/staff/bookings/BKSCN00003/check-in', { token: 'receptionToken', body: { roomId: '{{dirtyRoomId}}' }, description: 'Dọn phòng 105 trước khi chạy request này.' }),
      request('Đổi phòng khi đang ở', 'POST', '/api/staff/bookings/BKSCN00005/change-room', { token: 'receptionToken', body: { roomId: '{{readySuiteRoomId}}' } }),
      request('Gia hạn lưu trú', 'POST', '/api/staff/bookings/BKSCN00006/extend', { token: 'receptionToken', body: { newCheckOut: '{{threeDaysLater}}' } }),
      request('Check-out booking đã trả đủ', 'POST', '/api/staff/bookings/BKSCN00005/check-out', { token: 'receptionToken', body: { collectedAmount: 0, method: 'Cash' } })
    ], 'Các request thay đổi dữ liệu; chạy trên database thử và theo thứ tự phù hợp.'),

    folder('Manual - Stripe', [
      request('Tạo Stripe Checkout cho booking mới', 'POST', '/api/bookings/{{createdBookingCode}}/payments', { token: 'customerToken', description: 'Chỉ chạy với Stripe test key. Không chạy sau simulated-payment hoặc hủy booking.' }),
      request('Stripe return với session không hợp lệ', 'GET', '/api/payments/stripe/return?session_id=invalid-demo-session', { expected: 400, description: 'Có thể gọi Stripe gateway, chỉ chạy với cấu hình test.' })
    ], 'Request này gọi Stripe; chỉ dùng test key, không nằm trong smoke run.')
  ]
};

const values = {
  baseUrl: 'http://localhost:5160', demoPassword: 'Staff@123',
  customerEmail: 'khach@hotel.test', receptionEmail: 'letan@hotel.test',
  housekeepingEmail: 'buongphong@hotel.test', accountingEmail: 'ketoan@hotel.test',
  managerEmail: 'manager@hotel.test', adminEmail: 'admin@hotel.test',
  customerToken: '', receptionToken: '', housekeepingToken: '',
  accountingToken: '', managerToken: '', adminToken: '',
  standardRoomTypeId: '', dirtyRoomId: '', readySuiteRoomId: '', readyStandardRoomId: '',
  incidentRoomId: '', incidentId: '', createdIncidentId: '',
  counterBookingId: '', newCounterBookingId: '', guestId: '', createdBookingCode: ''
};
const environment = {
  name: 'ASPHotelM2631 Local Development',
  values: Object.entries(values).map(([key, value]) => ({ key, value, enabled: true, type: 'default' })),
  _postman_variable_scope: 'environment'
};

writeFileSync(new URL('ASPHotelM2631.collection.json', output), JSON.stringify(collection, null, 2) + '\n');
writeFileSync(new URL('ASPHotelM2631.local.postman_environment.json', output), JSON.stringify(environment, null, 2) + '\n');
