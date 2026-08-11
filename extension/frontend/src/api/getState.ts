import { axiosInstance } from '@/api/axios.ts';
import { parseFromApi } from '@/lib/api-transform.ts';
import { type ImpostorState, impostorStateSchema } from '../lib/schemas.ts';

export default async (serverUuid: string): Promise<ImpostorState> => {
  const { data } = await axiosInstance.get(`/api/client/servers/${serverUuid}/impostor/state`);

  return parseFromApi(impostorStateSchema, data.state);
};
