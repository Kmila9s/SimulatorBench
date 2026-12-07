-- Ejerce (sub-entidad): registro de 8 bits con habilitacion de carga y reinicio sincrono, instanciado dos veces por hi_acc_datapath.
library ieee;
use ieee.std_logic_1164.all;

entity hi_reg8 is
  port (
    clk  : in  std_logic;
    rst  : in  std_logic;
    load : in  std_logic;
    d    : in  std_logic_vector(7 downto 0);
    q    : out std_logic_vector(7 downto 0)
  );
end entity hi_reg8;

architecture rtl of hi_reg8 is
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        q <= (others => '0');
      elsif load = '1' then
        q <= d;
      end if;
    end if;
  end process;
end architecture rtl;
