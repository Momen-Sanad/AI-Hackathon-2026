// For the person who runs the server. Works while the server is running.
import { createAccounts, randomPassword } from './accounts.js';
import { readConfig } from './config.js';
import { openDatabase } from './database.js';
import { createSaves } from './saves.js';

const [command, username] = process.argv.slice(2);
const { dataFolder } = readConfig();

if (!(command === 'list' || (['reset-password', 'delete'].includes(command) && username))) {
  console.error('node admin.js list\nnode admin.js reset-password <username>\nnode admin.js delete <username>');
  process.exit(2);
}

const db = openDatabase(dataFolder);
const accounts = createAccounts(db);

if (command === 'list') {
  const players = accounts.list();
  for (const { username, createdAt, saves, lastSave } of players)
    console.log(`${username.padEnd(20)}  since ${createdAt.slice(0, 16)}  saves ${saves}  last ${lastSave?.slice(0, 16) ?? '-'}`);
  console.log(`${players.length} players in ${dataFolder}`);
} else {
  const user = accounts.find(username);
  if (!user) {
    console.error(`There is no player "${username}".`);
    process.exitCode = 1;
  } else if (command === 'reset-password') {
    const password = randomPassword();
    await accounts.setPassword(user, password);
    console.log(`New password of ${user.username}: ${password}\nIt is shown only now. All devices are signed out.`);
  } else {
    accounts.remove(user);
    await createSaves(db, dataFolder, console.error).removeAll(user);
    console.log(`Deleted ${user.username} and the saved stories.`);
  }
}
db.close();
