(function () {
  // The demo entry asks the server for a session: POST /api/v1/auth/demo-session signs in
  // the restricted demo account named in the deployment's configuration and returns a token
  // pair. No credential is carried in this file or in the page that loads it.
  // The logic lives in this external file because the site sends
  // Content-Security-Policy: script-src 'self', which blocks inline scripts.
  var SESSION = '/api/v1/auth/demo-session';
  var DEST = '/';

  function fail(msg) {
    var sp = document.getElementById('sp');
    if (sp) sp.style.display = 'none';
    var t = document.getElementById('t');
    var m = document.getElementById('m');
    if (t) t.textContent = 'تعذّر الدخول التجريبي';
    if (m) {
      m.innerHTML = '';
      m.appendChild(document.createTextNode(msg + ' '));
      var a = document.createElement('a');
      a.href = '/login';
      a.textContent = 'صفحة الدخول العادية';
      m.appendChild(a);
    }
  }

  // A returning visitor already holds a valid session: go straight in.
  function hasSession() {
    try {
      var token = localStorage.getItem('sm.access');
      if (!token) return false;
      var part = token.split('.')[1];
      if (!part) return false;
      part = part.replace(/-/g, '+').replace(/_/g, '/');
      part += new Array((4 - (part.length % 4)) % 4 + 1).join('=');
      var claims = JSON.parse(atob(part));
      if (!claims.exp) return true;
      if (claims.exp * 1000 > Date.now() + 60000) return true;
      localStorage.removeItem('sm.access');
      localStorage.removeItem('sm.refresh');
      return false;
    } catch (e) {
      return false;
    }
  }

  if (hasSession()) {
    location.replace(DEST);
    return;
  }

  fetch(SESSION, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: '{}',
    cache: 'no-store'
  })
    .then(function (r) {
      return r.text().then(function (text) {
        if (!r.ok) throw new Error('HTTP ' + r.status + ' ' + text.slice(0, 60));
        try {
          return JSON.parse(text);
        } catch (e) {
          throw new Error('رد غير متوقع: ' + text.slice(0, 60));
        }
      });
    })
    .then(function (d) {
      if (!d || !d.accessToken) throw new Error('مفيش توكن في الرد');
      try {
        localStorage.setItem('sm.access', d.accessToken);
        if (d.refreshToken) localStorage.setItem('sm.refresh', d.refreshToken);
      } catch (e) {
        return fail('المتصفح منع تخزين الجلسة.');
      }
      location.replace(DEST);
    })
    .catch(function (e) {
      fail('حصلت مشكلة (' + ((e && e.message) || e) + '). جرّب من');
    });
})();
