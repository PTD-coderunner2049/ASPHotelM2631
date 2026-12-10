(() => {
    const labels = { customer:'Khách hàng', receptionist:'Lễ tân', housekeeping:'Buồng phòng', accountant:'Kế toán', manager:'Quản lý', admin:'Admin' };
    const tokenKey = 'aurora.token', userKey = 'aurora.user';
    const login = document.querySelector('[data-login-form]');
    const register = document.querySelector('[data-register-form]');
    const verification = document.querySelector('[data-verification]');
    const otp = document.querySelector('[data-otp-form]');
    let verificationIdentifier = '';

    async function request(url, body) {
        const controller = new AbortController();
        const timeout = setTimeout(() => controller.abort(), 20000);
        try {
            const response = await fetch(url, { method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify(body), signal:controller.signal });
            let data = {};
            try { data = await response.json(); } catch { /* The server may return an empty or non-JSON error. */ }
            if (!response.ok) {
                const error = new Error(data.message || (response.status >= 500 ? 'Máy chủ gặp lỗi. Vui lòng thử lại sau.' : 'Thông tin chưa hợp lệ. Vui lòng kiểm tra lại.'));
                error.data = data;
                throw error;
            }
            return data;
        } catch (error) {
            if (error.name === 'AbortError') throw new Error('Yêu cầu mất quá nhiều thời gian. Hãy kiểm tra kết nối và thử lại.');
            if (error instanceof TypeError) throw new Error('Không kết nối được máy chủ. Hãy kiểm tra ứng dụng đang chạy.');
            throw error;
        } finally { clearTimeout(timeout); }
    }
    function feedback(form, text, isError = true) {
        const p = form.querySelector('.auth-feedback');
        p.textContent = text; p.hidden = false; p.className = `auth-feedback ${isError ? 'error' : 'info'}`;
    }
    async function busy(button, label, action) {
        if (button.disabled) return;
        const original = button.textContent; button.disabled = true; button.textContent = label;
        try { await action(); } finally { button.disabled = button.dataset.complete === 'true'; button.textContent = original; }
    }
    function showVerification(identifier, status) {
        verificationIdentifier = identifier;
        verification.hidden = false;
        verification.querySelector('[data-verification-identifier]').textContent = identifier;
        feedback(otp, status, false);
        otp.elements.code.focus();
    }
    login?.addEventListener('submit', async event => {
        event.preventDefault();
        const form = event.currentTarget, identifier = form.elements.identifier.value.trim();
        await busy(form.querySelector('[type=submit]'), 'Đang đăng nhập...', async () => {
            try {
                const result = await request('/api/sessions', { identifier, password:form.elements.password.value });
                if (!result.token || !result.user) throw new Error('Máy chủ không trả về phiên đăng nhập hợp lệ.');
                sessionStorage.setItem(tokenKey, result.token); sessionStorage.setItem(userKey, JSON.stringify(result.user));
                location.assign('/Dashboard/Index');
            } catch (error) {
                feedback(form, error.message);
                if (error.data?.requiresEmailVerification) showVerification(identifier, 'Email chưa xác thực. Nhập mã đã nhận hoặc chọn Gửi lại mã.');
            }
        });
    });
    register?.addEventListener('submit', async event => {
        event.preventDefault();
        const form = event.currentTarget, identifier = form.elements.identifier.value.trim(), password = form.elements.password.value;
        if (!form.elements.fullName.value.trim()) return feedback(form, 'Vui lòng nhập họ và tên.');
        if (password !== form.elements.confirmPassword.value) return feedback(form, 'Mật khẩu xác nhận chưa khớp.');
        if (!/\p{L}/u.test(password) || !/\p{Nd}/u.test(password)) return feedback(form, 'Mật khẩu phải có ít nhất một chữ và một số.');
        await busy(form.querySelector('[type=submit]'), 'Đang tạo tài khoản...', async () => {
            try {
                const result = await request('/api/users', { fullName:form.elements.fullName.value.trim(), identifier, password });
                form.hidden = true;
                if (result.requiresEmailVerification) showVerification(identifier, 'Tài khoản đã tạo. Nhập mã đã nhận; nếu chưa nhận được, chọn Gửi lại mã.');
                else { form.hidden = false; feedback(form, 'Đăng ký thành công. Bạn có thể đăng nhập.', false); form.querySelector('[type=submit]').dataset.complete = 'true'; }
            } catch (error) { feedback(form, error.message); }
        });
    });
    otp?.addEventListener('submit', async event => {
        event.preventDefault(); const form = event.currentTarget;
        await busy(form.querySelector('[type=submit]'), 'Đang xác thực...', async () => {
            try { const result = await request('/api/email-verifications/confirm', { identifier:verificationIdentifier, code:form.elements.code.value.trim() }); feedback(form, `${result.message} Bạn có thể đăng nhập.`, false); form.elements.code.disabled = true; form.querySelector('[type=submit]').dataset.complete = 'true'; form.querySelector('[data-resend]').hidden = true; }
            catch (error) { feedback(form, error.message); }
        });
    });
    document.querySelector('[data-resend]')?.addEventListener('click', async event => {
        await busy(event.currentTarget, 'Đang gửi...', async () => {
            try { const result = await request('/api/email-verifications', { identifier:verificationIdentifier }); feedback(otp, result.message, false); }
            catch (error) { feedback(otp, error.message); }
        });
    });

    let user = null; try { user = JSON.parse(sessionStorage.getItem(userKey)); } catch { /* no session */ }
    const aliases = { khachhang:'customer', letan:'receptionist', buongphong:'housekeeping', ketoan:'accountant' };
    const rawRole = (user?.role || '').toLowerCase(), role = aliases[rawRole] || rawRole;
    document.querySelectorAll('[data-roles]').forEach(x => x.hidden = !x.dataset.roles.split(' ').includes(role));
    document.querySelectorAll('[data-role-home]').forEach(x => x.hidden = x.dataset.roleHome !== role);
    document.querySelectorAll('[data-user-name]').forEach(x => x.textContent = user?.fullName || 'Khách');
    document.querySelectorAll('[data-user-role]').forEach(x => x.textContent = labels[role] || 'Chưa đăng nhập');
    document.querySelectorAll('[data-user-avatar]').forEach(x => x.textContent = (user?.fullName || 'K').slice(0,2).toUpperCase());
    document.querySelector('[data-demo-logout]')?.addEventListener('click', async () => {
        const token = sessionStorage.getItem(tokenKey);
        try { if (token) await fetch('/api/sessions/current', {method:'DELETE',headers:{Authorization:`Bearer ${token}`}}); }
        finally { sessionStorage.removeItem(tokenKey); sessionStorage.removeItem(userKey); location.assign('/Auth/Login'); }
    });
})();
