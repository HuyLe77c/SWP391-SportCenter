export const registrationLabels = {
  SingleSession: 'Chỉ đăng ký từng buổi',
  FullCourse: 'Chỉ đăng ký cả khóa',
  Both: 'Đăng ký từng buổi hoặc cả khóa',
};

export const registrationOptions = Object.entries(registrationLabels).map(([value, label]) => ({ value, label }));
export const allowsSingle = (cls) => cls.registrationType !== 'FullCourse';
export const allowsCourse = (cls) => cls.registrationType !== 'SingleSession';
