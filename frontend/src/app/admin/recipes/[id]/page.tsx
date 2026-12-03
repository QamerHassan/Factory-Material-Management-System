'use client';

import React, { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { useParams, useRouter } from 'next/navigation';
import { AppShell } from '@/components/layout/AppShell';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { recipesApi } from '@/lib/recipesApi';
import { RecipeDto, RecipeScalingResultDto } from '@/types/recipes';
import {
  ScrollText,
  Scale,
  ArrowLeft,
  CheckCircle2,
  AlertTriangle,
  Package,
  Layers,
  Sparkles,
  Calculator,
  RefreshCw,
  Archive,
  CheckCircle,
  HelpCircle,
  ShieldCheck,
  AlertCircle,
} from 'lucide-react';

export default function RecipeDetailsAndScalingPage() {
  const params = useParams();
  const router = useRouter();
  const recipeId = params.id as string;

  const [recipe, setRecipe] = useState<RecipeDto | null>(null);
  const [isLoadingRecipe, setIsLoadingRecipe] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  // Scaling state
  const [targetQuantity, setTargetQuantity] = useState<number>(0);
  const [scalingResult, setScalingResult] = useState<RecipeScalingResultDto | null>(null);
  const [isCalculating, setIsCalculating] = useState(false);
  const [calcError, setCalcError] = useState<string | null>(null);

  // Action state
  const [confirmAction, setConfirmAction] = useState<'activate' | 'retire' | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  // Load Recipe Details
  const fetchRecipe = useCallback(async () => {
    if (!recipeId) return;
    setIsLoadingRecipe(true);
    setLoadError(null);
    try {
      const data = await recipesApi.getById(recipeId);
      setRecipe(data);
      setTargetQuantity(data.outputQuantity); // default target to standard batch size
    } catch (err: unknown) {
      console.error('Failed to load recipe:', err);
      setLoadError('Recipe not found or failed to load.');
    } finally {
      setIsLoadingRecipe(false);
    }
  }, [recipeId]);

  // Calculate Requirements
  const fetchRequirements = useCallback(
    async (qty: number) => {
      if (!recipeId || qty <= 0) return;
      setIsCalculating(true);
      setCalcError(null);
      try {
        const result = await recipesApi.calculateRequirements(recipeId, qty);
        setScalingResult(result);
      } catch (err: unknown) {
        console.error('Failed to calculate requirements:', err);
        const msg =
          (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
          'Failed to calculate ingredients.';
        setCalcError(msg);
      } finally {
        setIsCalculating(false);
      }
    },
    [recipeId]
  );

  useEffect(() => {
    fetchRecipe();
  }, [fetchRecipe]);

  // Trigger calculation when target quantity changes or recipe is loaded
  useEffect(() => {
    if (recipe && targetQuantity > 0) {
      const timer = setTimeout(() => {
        fetchRequirements(targetQuantity);
      }, 300);
      return () => clearTimeout(timer);
    }
  }, [recipe, targetQuantity, fetchRequirements]);

  const handleQuickScale = (multiplier: number) => {
    if (!recipe) return;
    const newQty = Math.round(recipe.outputQuantity * multiplier * 100) / 100;
    setTargetQuantity(newQty);
  };

  const handleExecuteAction = async () => {
    if (!confirmAction || !recipe) return;
    setIsActionLoading(true);
    try {
      if (confirmAction === 'activate') {
        await recipesApi.activate(recipe.id);
      } else {
        await recipesApi.retire(recipe.id);
      }
      setConfirmAction(null);
      fetchRecipe();
    } catch (err: unknown) {
      const msg =
        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
        'Action failed.';
      alert(msg);
    } finally {
      setIsActionLoading(false);
    }
  };

  const renderStatusBadge = (status: string) => {
    switch (status) {
      case 'ACTIVE':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold"
            style={{
              background: 'rgba(16, 185, 129, 0.12)',
              color: '#10b981',
              border: '1px solid rgba(16, 185, 129, 0.3)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-500 animate-pulse" />
            ACTIVE FORMULA
          </span>
        );
      case 'DRAFT':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold"
            style={{
              background: 'rgba(245, 158, 11, 0.12)',
              color: '#f59e0b',
              border: '1px solid rgba(245, 158, 11, 0.3)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-amber-500" />
            DRAFT
          </span>
        );
      case 'RETIRED':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold"
            style={{
              background: 'var(--bg-elevated)',
              color: 'var(--text-muted)',
              border: '1px solid var(--border-base)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-zinc-400" />
            RETIRED
          </span>
        );
      default:
        return <span>{status}</span>;
    }
  };

  if (isLoadingRecipe) {
    return (
      <AppShell allowedRoles={['ADMIN', 'PRODUCTION']}>
        <div className="py-24 flex flex-col items-center justify-center gap-3 text-zinc-400">
          <div className="w-8 h-8 border-2 border-cyan-500 border-t-transparent rounded-full animate-spin" />
          <p className="text-sm">Loading formula & stock metrics...</p>
        </div>
      </AppShell>
    );
  }

  if (loadError || !recipe) {
    return (
      <AppShell allowedRoles={['ADMIN', 'PRODUCTION']}>
        <div className="p-12 text-center rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)]">
          <AlertCircle className="w-12 h-12 mx-auto mb-3 text-rose-500" />
          <h3 className="text-base font-semibold text-[var(--text-primary)]">Formula Not Found</h3>
          <p className="text-sm text-[var(--text-secondary)] mt-1 mb-4">
            {loadError || 'The requested recipe does not exist or has been removed.'}
          </p>
          <Link
            href="/admin/recipes"
            className="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-sm font-medium bg-[var(--color-primary)] text-[var(--color-primary-fg)]"
          >
            <ArrowLeft className="w-4 h-4" />
            Back to Recipes
          </Link>
        </div>
      </AppShell>
    );
  }

  return (
    <AppShell
      allowedRoles={['ADMIN', 'PRODUCTION']}
      pageTitle={recipe.name}
      pageSubtitle={`Bill of Materials for ${recipe.productName} (${recipe.productCode})`}
    >
      <div className="space-y-6">
        {/* Navigation & Header Actions */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <Link
              href="/admin/recipes"
              className="p-2 rounded-xl text-zinc-400 hover:text-zinc-200 hover:bg-[var(--bg-elevated)] border border-[var(--border-base)] transition-colors"
            >
              <ArrowLeft className="w-4 h-4" />
            </Link>
            <div>
              <div className="flex items-center gap-2">
                <span className="text-xs font-mono font-bold px-2 py-0.5 rounded-md bg-zinc-800 text-cyan-400 border border-zinc-700">
                  {recipe.productCode}
                </span>
                <span className="text-xs font-semibold px-2 py-0.5 rounded-md bg-[var(--bg-elevated)] text-[var(--text-secondary)]">
                  v{recipe.version}
                </span>
                {renderStatusBadge(recipe.status)}
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2">
            {recipe.status === 'DRAFT' && (
              <button
                onClick={() => setConfirmAction('activate')}
                className="inline-flex items-center gap-2 px-3.5 py-2 rounded-xl text-xs font-semibold bg-emerald-500/10 text-emerald-400 hover:bg-emerald-500/20 border border-emerald-500/30 transition-colors"
              >
                <CheckCircle className="w-4 h-4" />
                <span>Activate Formula</span>
              </button>
            )}

            {recipe.status === 'ACTIVE' && (
              <button
                onClick={() => setConfirmAction('retire')}
                className="inline-flex items-center gap-2 px-3.5 py-2 rounded-xl text-xs font-semibold bg-amber-500/10 text-amber-400 hover:bg-amber-500/20 border border-amber-500/30 transition-colors"
              >
                <Archive className="w-4 h-4" />
                <span>Retire Formula</span>
              </button>
            )}
          </div>
        </div>

        {/* Master Recipe Overview Card */}
        <div className="grid grid-cols-1 md:grid-cols-4 gap-4 p-5 rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)]">
          <div className="space-y-1">
            <span className="text-xs text-[var(--text-muted)] font-medium">Product / Target</span>
            <div className="text-sm font-bold text-[var(--text-primary)]">
              {recipe.productName}
            </div>
            <div className="text-xs text-[var(--text-secondary)]">
              Type: {recipe.productType}
            </div>
          </div>

          <div className="space-y-1">
            <span className="text-xs text-[var(--text-muted)] font-medium">Standard Batch Size</span>
            <div className="text-sm font-bold text-cyan-400">
              {recipe.outputQuantity.toLocaleString()} {recipe.outputUnitAbbreviation}
            </div>
            <div className="text-xs text-[var(--text-secondary)]">
              Expected Yield: {recipe.expectedYield}%
            </div>
          </div>

          <div className="space-y-1">
            <span className="text-xs text-[var(--text-muted)] font-medium">Ingredients Count</span>
            <div className="text-sm font-bold text-[var(--text-primary)]">
              {recipe.lines.length} items
            </div>
            <div className="text-xs text-[var(--text-secondary)]">
              Version {recipe.version} • {recipe.status}
            </div>
          </div>

          <div className="space-y-1">
            <span className="text-xs text-[var(--text-muted)] font-medium">Formula Notes</span>
            <div className="text-xs text-[var(--text-secondary)] line-clamp-2">
              {recipe.description || 'No special notes recorded.'}
            </div>
          </div>
        </div>

        {/* SCALING & SHORTAGE CALCULATOR SECTION */}
        <div className="rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)] overflow-hidden">
          {/* Header & Controls */}
          <div className="p-5 border-b border-[var(--border-base)] bg-gradient-to-r from-cyan-950/20 via-transparent to-transparent">
            <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-4">
              <div>
                <h3 className="text-base font-bold text-[var(--text-primary)] flex items-center gap-2">
                  <Scale className="w-5 h-5 text-cyan-400" />
                  <span>Batch Scaling & Stock Shortage Check</span>
                </h3>
                <p className="text-xs text-[var(--text-secondary)] mt-0.5">
                  Calculate precise ingredient requirements for any planned output quantity and cross-reference against current non-expired inventory stock.
                </p>
              </div>

              {/* Chosen Output Quantity Input & Multipliers */}
              <div className="flex flex-wrap items-center gap-2">
                <div className="flex items-center gap-2 bg-[var(--bg-elevated)] p-1.5 rounded-xl border border-[var(--border-base)]">
                  <span className="text-xs font-medium text-[var(--text-muted)] pl-2">Planned Output:</span>
                  <input
                    type="number"
                    step="0.01"
                    min="0.01"
                    value={targetQuantity}
                    onChange={(e) => setTargetQuantity(parseFloat(e.target.value) || 0)}
                    className="w-28 px-2.5 py-1 text-sm font-bold rounded-lg border bg-[var(--bg-surface)] text-cyan-400 border-[var(--border-base)] focus:outline-none focus:ring-1 focus:ring-cyan-500"
                  />
                  <span className="text-xs font-semibold text-[var(--text-primary)] pr-2">
                    {recipe.outputUnitAbbreviation}
                  </span>
                </div>

                {/* Quick scale multiplier chips */}
                <div className="flex items-center gap-1 bg-[var(--bg-elevated)] p-1 rounded-xl border border-[var(--border-base)]">
                  {[0.5, 1, 2, 5, 10].map((m) => (
                    <button
                      key={m}
                      onClick={() => handleQuickScale(m)}
                      className={`px-2 py-1 text-xs font-medium rounded-lg transition-colors ${
                        scalingResult && Math.abs(scalingResult.scaleFactor - m) < 0.001
                          ? 'bg-cyan-500/20 text-cyan-300 font-bold'
                          : 'text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
                      }`}
                    >
                      {m}x
                    </button>
                  ))}
                </div>

                <button
                  onClick={() => fetchRequirements(targetQuantity)}
                  disabled={isCalculating}
                  className="p-2 rounded-xl text-cyan-400 hover:bg-cyan-500/10 border border-cyan-500/30 transition-colors"
                  title="Recalculate Requirements"
                >
                  <RefreshCw className={`w-4 h-4 ${isCalculating ? 'animate-spin' : ''}`} />
                </button>
              </div>
            </div>
          </div>

          {/* Shortage Summary Banner */}
          {calcError ? (
            <div className="m-5 p-4 rounded-xl bg-rose-500/10 border border-rose-500/30 text-rose-400 text-xs flex items-center gap-2.5">
              <AlertCircle className="w-5 h-5 flex-shrink-0" />
              <span>{calcError}</span>
            </div>
          ) : scalingResult ? (
            <div className="p-5 pb-0">
              {scalingResult.hasShortage ? (
                <div className="p-4 rounded-xl bg-rose-500/10 border border-rose-500/30 flex items-start gap-3.5">
                  <AlertTriangle className="w-5 h-5 text-rose-400 flex-shrink-0 mt-0.5 animate-bounce" />
                  <div className="space-y-1">
                    <h4 className="text-sm font-bold text-rose-400">
                      Shortage Warning: Insufficient Available Inventory
                    </h4>
                    <p className="text-xs text-rose-300/90 leading-relaxed">
                      One or more ingredients lack sufficient non-expired physical stock to fulfill this planned batch size of{' '}
                      <strong className="underline">
                        {scalingResult.targetOutputQuantity.toLocaleString()}{' '}
                        {scalingResult.outputUnitAbbreviation}
                      </strong>{' '}
                      (Scale Factor: {scalingResult.scaleFactor.toFixed(2)}x). Review line shortages below before scheduling production.
                    </p>
                  </div>
                </div>
              ) : (
                <div className="p-4 rounded-xl bg-emerald-500/10 border border-emerald-500/30 flex items-start gap-3.5">
                  <CheckCircle2 className="w-5 h-5 text-emerald-400 flex-shrink-0 mt-0.5" />
                  <div className="space-y-1">
                    <h4 className="text-sm font-bold text-emerald-400">
                      Stock Fully Available
                    </h4>
                    <p className="text-xs text-emerald-300/90 leading-relaxed">
                      All required ingredients have sufficient non-expired inventory stock to fulfill this planned batch size of{' '}
                      <strong>
                        {scalingResult.targetOutputQuantity.toLocaleString()}{' '}
                        {scalingResult.outputUnitAbbreviation}
                      </strong>{' '}
                      (Scale Factor: {scalingResult.scaleFactor.toFixed(2)}x).
                    </p>
                  </div>
                </div>
              )}
            </div>
          ) : null}

          {/* Detailed Ingredients Table */}
          <div className="p-5 overflow-x-auto">
            <table className="w-full text-left text-xs border-collapse">
              <thead>
                <tr className="border-b border-[var(--border-base)] text-[var(--text-muted)] font-semibold">
                  <th className="pb-3 pr-4">Ingredient Material</th>
                  <th className="pb-3 px-3">Type</th>
                  <th className="pb-3 px-3 text-right">Scaled Net</th>
                  <th className="pb-3 px-3 text-right">Wastage %</th>
                  <th className="pb-3 px-3 text-right">Gross Recipe Req</th>
                  <th className="pb-3 px-3 text-right">Conversion</th>
                  <th className="pb-3 px-3 text-right font-bold text-[var(--text-primary)]">
                    Total Req (Stock Unit)
                  </th>
                  <th className="pb-3 px-3 text-right">Available Stock</th>
                  <th className="pb-3 pl-3 text-center">Stock Feasibility</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border-base)]">
                {scalingResult?.ingredients.map((ing) => (
                  <tr
                    key={ing.materialId}
                    className={`transition-colors ${
                      ing.isShort ? 'bg-rose-500/5 hover:bg-rose-500/10' : 'hover:bg-[var(--bg-elevated)]'
                    }`}
                  >
                    {/* Material Name & Code */}
                    <td className="py-3.5 pr-4">
                      <div className="font-bold text-[var(--text-primary)]">
                        {ing.materialName}
                      </div>
                      <div className="font-mono text-[11px] text-zinc-400">
                        {ing.materialCode}
                      </div>
                    </td>

                    {/* Material Type */}
                    <td className="py-3.5 px-3">
                      <span className="px-2 py-0.5 rounded text-[10px] font-medium bg-zinc-800 text-zinc-300 border border-zinc-700">
                        {ing.materialType}
                      </span>
                    </td>

                    {/* Scaled Net */}
                    <td className="py-3.5 px-3 text-right font-mono">
                      {ing.scaledQuantity.toLocaleString(undefined, {
                        minimumFractionDigits: 2,
                        maximumFractionDigits: 3,
                      })}{' '}
                      <span className="text-[var(--text-muted)]">{ing.recipeUnitAbbreviation}</span>
                    </td>

                    {/* Wastage */}
                    <td className="py-3.5 px-3 text-right font-mono text-[var(--text-secondary)]">
                      {ing.allowedWastagePercentage > 0 ? (
                        <span>+{ing.allowedWastagePercentage}%</span>
                      ) : (
                        <span className="text-zinc-500">0%</span>
                      )}
                    </td>

                    {/* Gross in recipe unit */}
                    <td className="py-3.5 px-3 text-right font-mono font-medium text-[var(--text-primary)]">
                      {ing.grossRequiredInRecipeUnit.toLocaleString(undefined, {
                        minimumFractionDigits: 2,
                        maximumFractionDigits: 3,
                      })}{' '}
                      <span className="text-[var(--text-muted)]">{ing.recipeUnitAbbreviation}</span>
                    </td>

                    {/* Conversion note */}
                    <td className="py-3.5 px-3 text-right font-mono text-[11px] text-[var(--text-muted)]">
                      {ing.recipeUnitAbbreviation !== ing.stockUnitAbbreviation ? (
                        <span title={`1 ${ing.recipeUnitAbbreviation} = ${ing.conversionFactor} ${ing.stockUnitAbbreviation}`}>
                          × {ing.conversionFactor}
                        </span>
                      ) : (
                        <span className="text-zinc-500">1:1</span>
                      )}
                    </td>

                    {/* Total required in Stock unit */}
                    <td className="py-3.5 px-3 text-right font-mono font-bold text-cyan-400">
                      {ing.totalRequiredInStockUnit.toLocaleString(undefined, {
                        minimumFractionDigits: 2,
                        maximumFractionDigits: 3,
                      })}{' '}
                      <span className="text-zinc-400">{ing.stockUnitAbbreviation}</span>
                    </td>

                    {/* Current Available Stock */}
                    <td className="py-3.5 px-3 text-right font-mono font-medium">
                      <span
                        className={
                          ing.availableNonExpiredStock <= 0
                            ? 'text-rose-400 font-bold'
                            : 'text-[var(--text-primary)]'
                        }
                      >
                        {ing.availableNonExpiredStock.toLocaleString(undefined, {
                          minimumFractionDigits: 2,
                          maximumFractionDigits: 3,
                        })}{' '}
                        <span className="text-[var(--text-muted)]">{ing.stockUnitAbbreviation}</span>
                      </span>
                    </td>

                    {/* Status Badge & Shortage */}
                    <td className="py-3.5 pl-3 text-center">
                      {ing.isShort ? (
                        <div className="flex flex-col items-center gap-1">
                          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-[11px] font-bold bg-rose-500/20 text-rose-400 border border-rose-500/40 animate-pulse">
                            <AlertTriangle className="w-3 h-3" />
                            <span>Short by {ing.shortageQuantity.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })} {ing.stockUnitAbbreviation}</span>
                          </span>
                        </div>
                      ) : (
                        <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-[11px] font-semibold bg-emerald-500/10 text-emerald-400 border border-emerald-500/30">
                          <CheckCircle2 className="w-3 h-3" />
                          <span>In Stock</span>
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Unit Conversion Transparency Footer */}
          <div className="p-4 bg-[var(--bg-elevated)] border-t border-[var(--border-base)] text-xs text-[var(--text-secondary)] flex items-center justify-between gap-4">
            <div className="flex items-center gap-2">
              <ShieldCheck className="w-4 h-4 text-emerald-400 flex-shrink-0" />
              <span>
                Available stock reflects <strong>FEFO non-expired active stock</strong> only. Expired batches and reserved stock are strictly excluded.
              </span>
            </div>
            <div className="text-[11px] text-[var(--text-muted)] font-mono">
              Auto-converted via master units conversion table
            </div>
          </div>
        </div>
      </div>

      {/* Confirmation Dialog */}
      <ConfirmDialog
        isOpen={!!confirmAction}
        onCancel={() => setConfirmAction(null)}
        onConfirm={handleExecuteAction}
        title={
          confirmAction === 'activate'
            ? `Activate Formula "${recipe.name}"?`
            : `Retire Formula "${recipe.name}"?`
        }
        message={
          confirmAction === 'activate'
            ? 'Activating this formula will set it as the official production BOM. Note: Only ONE version per product may be active at any time.'
            : 'Retiring this formula will prevent it from being used for new production batches.'
        }
        confirmText={confirmAction === 'activate' ? 'Activate Recipe' : 'Retire Recipe'}
        isDestructive={confirmAction === 'retire'}
        isLoading={isActionLoading}
      />
    </AppShell>
  );
}
