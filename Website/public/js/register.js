import { accountForm } from '/js/login.js';

// The same rules as Website/server/accounts.js.
accountForm('/register', {
  username: (name) => (/^[A-Za-z0-9_\-\u0621-\u063A\u0641-\u064A\u0671-\u06D3]{3,20}$/.test(name.normalize('NFC')) ? '' : 'bad_username'),
  password: (password) => (password.length >= 8 ? '' : 'bad_password')
});
