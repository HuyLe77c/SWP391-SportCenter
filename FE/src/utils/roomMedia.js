const STORAGE_KEY = 'sporthub_room_images_v1';

export const PRESET_ROOM_IMAGES = [
  { label: 'Gym & Strength', url: '/images/hero-center.jpg' },
  { label: 'Studio Yoga', url: '/images/studio-wellness.jpg' },
  { label: 'Boxing & Võ thuật', url: '/images/boxing-arena.jpg' },
  { label: 'Hồ bơi 4 mùa', url: '/images/aqua-pool.jpg' },
  { label: 'Khu Cardio', url: '/images/cardio-lounge.jpg' },
  { label: 'Sân Bóng chuyền', url: '/images/volleyball-court.jpg' },
  { label: 'Sân Bóng đá', url: '/images/football-pitch.jpg' },
  { label: 'Sân Cầu lông', url: '/images/badminton-court.jpg' },
];

function normalizeKey(str) {
  return String(str || '')
    .trim()
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd');
}

function readImageMap() {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? JSON.parse(raw) : {};
  } catch {
    return {};
  }
}

function writeImageMap(map) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(map));
  } catch {
    // ignore storage quota errors
  }
}

function keysForRoom({ roomId, id, code, name } = {}) {
  const keys = [];
  const rid = roomId || id;
  if (rid) keys.push(`id:${rid}`);
  if (code) keys.push(`code:${normalizeKey(code)}`);
  if (name) keys.push(`name:${normalizeKey(name)}`);
  return keys;
}

export function getCustomRoomImage(roomOrName) {
  const map = readImageMap();
  const target =
    typeof roomOrName === 'string'
      ? { name: roomOrName }
      : roomOrName || {};
  for (const key of keysForRoom(target)) {
    if (map[key]) return map[key];
  }
  return null;
}

export function saveCustomRoomImage(room, imageUrl) {
  if (!room) return;
  const map = readImageMap();
  const keys = keysForRoom(room);
  if (!imageUrl) {
    keys.forEach((k) => delete map[k]);
  } else {
    keys.forEach((k) => {
      map[k] = imageUrl;
    });
  }
  writeImageMap(map);
}

export function resolveFacilityImage({ room, roomName, sportName, className } = {}) {
  if (room?.imageUrl) return room.imageUrl;
  const custom = getCustomRoomImage(room || roomName);
  if (custom) return custom;

  const text = normalizeKey(
    `${sportName || ''} ${roomName || room?.name || ''} ${room?.code || ''} ${room?.description || ''} ${className || ''}`
  );
  if (/(boi|swim|aqua|ho boi|pool)/.test(text)) return '/images/aqua-pool.jpg';
  if (/(bong chuyen|volleyball)/.test(text)) return '/images/volleyball-court.jpg';
  if (/(bong da|football|soccer|futsal|san co)/.test(text)) return '/images/football-pitch.jpg';
  if (/(cau long|badminton)/.test(text)) return '/images/badminton-court.jpg';
  if (/(boxing|muay|kickbox|vo thuat)/.test(text)) return '/images/boxing-arena.jpg';
  if (/(yoga|pilates|gian co|stretch|zen)/.test(text)) return '/images/studio-wellness.jpg';
  if (/(cardio|hiit|aerobic|cycling|studio_a|phong a)/.test(text)) return '/images/cardio-lounge.jpg';
  return '/images/hero-center.jpg';
}

export function compressImageFile(file, maxWidth = 960, quality = 0.82) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onerror = () => reject(new Error('Không đọc được file ảnh.'));
    reader.onload = () => {
      const img = new Image();
      img.onerror = () => reject(new Error('File không phải ảnh hợp lệ.'));
      img.onload = () => {
        const scale = img.width > maxWidth ? maxWidth / img.width : 1;
        const w = Math.max(1, Math.round(img.width * scale));
        const h = Math.max(1, Math.round(img.height * scale));
        const canvas = document.createElement('canvas');
        canvas.width = w;
        canvas.height = h;
        const ctx = canvas.getContext('2d');
        ctx.drawImage(img, 0, 0, w, h);
        resolve(canvas.toDataURL('image/jpeg', quality));
      };
      img.src = String(reader.result);
    };
    reader.readAsDataURL(file);
  });
}
