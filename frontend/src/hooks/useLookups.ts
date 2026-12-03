import { useState, useEffect, useCallback } from 'react';
import { masterDataApi } from '@/lib/masterDataApi';
import { LookupItem } from '@/types/masterData';

// Module-level in-memory cache to prevent duplicate fetches across pages
const cache: {
  categories?: LookupItem[];
  units?: LookupItem[];
  materials?: LookupItem[];
  suppliers?: LookupItem[];
  vehicles?: LookupItem[];
  drivers?: LookupItem[];
  lastFetched?: number;
} = {};

const CACHE_TTL_MS = 60 * 1000; // 1 minute

export function useLookups() {
  const [categories, setCategories] = useState<LookupItem[]>(cache.categories || []);
  const [units, setUnits] = useState<LookupItem[]>(cache.units || []);
  const [materials, setMaterials] = useState<LookupItem[]>(cache.materials || []);
  const [suppliers, setSuppliers] = useState<LookupItem[]>(cache.suppliers || []);
  const [vehicles, setVehicles] = useState<LookupItem[]>(cache.vehicles || []);
  const [drivers, setDrivers] = useState<LookupItem[]>(cache.drivers || []);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const fetchLookups = useCallback(async (force = false) => {
    const isExpired = !cache.lastFetched || Date.now() - cache.lastFetched > CACHE_TTL_MS;
    if (!force && !isExpired && cache.categories) {
      return;
    }

    setIsLoading(true);
    setError(null);

    try {
      const [cats, uns, mats, sups, vehs, drvs] = await Promise.all([
        masterDataApi.lookups.getCategories(),
        masterDataApi.lookups.getUnits(),
        masterDataApi.lookups.getMaterials(),
        masterDataApi.lookups.getSuppliers(),
        masterDataApi.lookups.getVehicles(),
        masterDataApi.lookups.getDrivers(),
      ]);

      cache.categories = cats;
      cache.units = uns;
      cache.materials = mats;
      cache.suppliers = sups;
      cache.vehicles = vehs;
      cache.drivers = drvs;
      cache.lastFetched = Date.now();

      setCategories(cats);
      setUnits(uns);
      setMaterials(mats);
      setSuppliers(sups);
      setVehicles(vehs);
      setDrivers(drvs);
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Failed to load lookups.';
      setError(msg);
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchLookups();
  }, [fetchLookups]);

  return {
    categories,
    units,
    materials,
    suppliers,
    vehicles,
    drivers,
    isLoading,
    error,
    refresh: () => fetchLookups(true),
  };
}
