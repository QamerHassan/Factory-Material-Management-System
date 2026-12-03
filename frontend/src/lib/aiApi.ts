import api from './api';
import {
  AiServiceStatus,
  AiForecastResponse,
  AiReorderSuggestionsResponse,
  AiAnomalyCheckResponse,
  AiMaterialAnomalyResult,
  AiRequestHintRequest,
  AiRequestHintResponse,
} from '@/types/ai';

export const aiApi = {
  getStatus: async (): Promise<AiServiceStatus> => {
    const res = await api.get('/v1/ai/status');
    return res.data?.data || res.data;
  },

  getForecast: async (materialId: string, forecastDays = 30): Promise<AiForecastResponse> => {
    const res = await api.get(`/v1/ai/forecast/${materialId}`, {
      params: { forecastDays },
    });
    return res.data?.data || res.data;
  },

  getReorderSuggestions: async (): Promise<AiReorderSuggestionsResponse> => {
    const res = await api.get('/v1/ai/reorder-suggestions');
    return res.data?.data || res.data;
  },

  getAnomalies: async (): Promise<AiAnomalyCheckResponse> => {
    const res = await api.get('/v1/ai/anomalies');
    return res.data?.data || res.data;
  },

  getMaterialAnomalies: async (materialId: string): Promise<AiMaterialAnomalyResult> => {
    const res = await api.get(`/v1/ai/anomalies/${materialId}`);
    return res.data?.data || res.data;
  },

  getRequestHint: async (request: AiRequestHintRequest): Promise<AiRequestHintResponse> => {
    const res = await api.post('/v1/ai/request-hint', request);
    return res.data?.data || res.data;
  },
};
