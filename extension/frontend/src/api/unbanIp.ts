import { axiosInstance } from '@/api/axios.ts';

export default async (serverUuid: string, ip: string): Promise<void> => {
  await axiosInstance.delete(`/api/client/servers/${serverUuid}/impostor/bans/${encodeURIComponent(ip)}`);
};
