export interface RecipeLineDto {
  id: string;
  recipeId: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  materialType: string;
  quantity: number;
  unitId: string;
  unitName: string;
  unitAbbreviation: string;
  allowedWastagePercentage: number;
  notes?: string;
}

export interface RecipeDto {
  id: string;
  productId: string;
  productCode: string;
  productName: string;
  productType: string;
  name: string;
  description?: string;
  outputQuantity: number;
  outputUnitId: string;
  outputUnitName: string;
  outputUnitAbbreviation: string;
  expectedYield: number;
  version: number;
  status: 'DRAFT' | 'ACTIVE' | 'RETIRED';
  createdAt: string;
  updatedAt: string;
  lines: RecipeLineDto[];
}

export interface CreateRecipeLineDto {
  materialId: string;
  quantity: number;
  unitId: string;
  allowedWastagePercentage: number;
  notes?: string;
}

export interface CreateRecipeDto {
  productId: string;
  name: string;
  description?: string;
  outputQuantity: number;
  outputUnitId: string;
  expectedYield: number;
  lines: CreateRecipeLineDto[];
}

export interface UpdateRecipeDto {
  name: string;
  description?: string;
  outputQuantity: number;
  outputUnitId: string;
  expectedYield: number;
  lines: CreateRecipeLineDto[];
}

export interface RecipeFilterParams {
  page?: number;
  pageSize?: number;
  productId?: string;
  status?: string;
  search?: string;
}

export interface RequiredIngredientDto {
  materialId: string;
  materialCode: string;
  materialName: string;
  materialType: string;
  scaledQuantity: number;
  recipeUnitAbbreviation: string;
  recipeUnitId: string;
  allowedWastagePercentage: number;
  grossRequiredInRecipeUnit: number;
  stockUnitId: string;
  stockUnitAbbreviation: string;
  conversionFactor: number;
  totalRequiredInStockUnit: number;
  availableNonExpiredStock: number;
  shortageQuantity: number;
  isShort: boolean;
  warningMessage?: string;
}

export interface RecipeScalingResultDto {
  recipeId: string;
  recipeName: string;
  productId: string;
  productCode: string;
  productName: string;
  baseOutputQuantity: number;
  targetOutputQuantity: number;
  outputUnitAbbreviation: string;
  scaleFactor: number;
  ingredients: RequiredIngredientDto[];
  hasShortage: boolean;
}
